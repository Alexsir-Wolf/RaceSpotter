# Le Mans Ultimate

## Fonte e licença do layout

- **Fonte:** headers do SDK de plugins da Studio 397 que acompanham o jogo, em `Le Mans Ultimate/Support/SharedMemoryInterface/` (`SharedMemoryInterface.hpp`, `InternalsPlugin.hpp`).
- **Licença dos headers:** "© Studio 397 BV and Motorsport Games Inc. Pode ser usado somente para desenvolver plugins ou extensões para produtos da Studio 397. Redistribuição ou modificação não permitidas."
- **Como o RaceSpotter usa:**
  - não copia nem redistribui os headers;
  - reimplementa em C# apenas o layout binário (`src/RaceSpotter.Telemetry/Games/Lmu/LmuLayout.cs`), para ler a memória que o jogo publica para extensões;
  - só lê, e nunca escreve nos dados do jogo. A única escrita é na trava compartilhada, que faz parte do protocolo de leitura.

## Interface

| Recurso | Nome | Uso |
|---|---|---|
| Memória | `LMU_Data` | `SharedMemoryLayout`: genérico, caminhos, scoring e telemetria (324.824 bytes) |
| Trava | `LMU_SharedMemoryLockData` + evento `LMU_SharedMemoryLockEvent` | Spin em `busy`; ao liberar, sinaliza o evento se houver quem espera |
| Frame novo | eventos `LMU_Data_HoldEvent`, depois `LMU_Data_DataEvent` | Espera na ordem do SDK, sem polling |

- Não precisa de plugin nem de configuração no jogo.
- O processo do jogo é `Le Mans Ultimate.exe`.

## Campos usados

| Spotter | Origem | Conversão |
|---|---|---|
| Id | `TelemInfoV01.mID` | slot do jogo |
| X, Z | `mPos.x`, `mPos.z` | O mundo é de mão esquerda com +Y para cima, igual à convenção do RaceSpotter |
| Rumo | `mOri` | O +Z local aponta para trás, então a frente no mundo é `(−mOri[0].z, −mOri[2].z)` e o rumo é `atan2(fx, fz)` |
| Velocidade | `mLocalVel` | módulo do vetor (m/s) |
| Carro no pit | `VehicleScoringInfoV01.mInPits` | casado pelo `mID`, não pela posição no array |
| Jogador | `telemetry.playerVehicleIdx` / `playerHasVehicle` | — |
| Fora de sessão | `ScoringInfoV01.mInRealtime == 0` ou sem carro do jogador | `NotInSession` |
| Formação | `mGamePhase == 3` | `Formation` |
| Replay | `mControl == 3` no carro do jogador | `Replay` |

- **Dimensões do carro:** o LMU não publica. Usa o padrão das opções (4,5 × 1,8 m).
- **Dado novo:** detectado pela mudança de `mElapsedTime`.

## Verificação

- **Layout:** os testes conferem tamanhos e offsets contra o cálculo feito à mão a partir dos headers (`LmuLayoutTests`). Os dois batem em todas as structs.
- **Mapeamento:** testado com memória sintética (`LmuMapperTests`): rumo, velocidade, pit pelo id, status e zero alocação.
- **Desempenho:** o `Map` com 60 carros leva cerca de 0,56 µs e aloca 0 B (`LmuMapperBenchmarks`). O `Read` inteiro, pela memória compartilhada com 64 carros, também aloca 0 B em cada caminho por frame: frame novo, repetido, menu, layout incompatível, trava ocupada pelo jogo e jogo esperando a trava (`LmuReadAllocationTests`, RN-34).
- **No jogo:** aprovado em 2026-12-01 (LMU 1.4.2, Portimão, 38 carros): dados a ~51 Hz e os 18 itens do roteiro manual.
- **No menu:** a memória existe, mas fica zerada, e os eventos `LMU_Data_*` só são criados ao entrar numa sessão. Com `activeVehicles` zerado, o Painel e o tray mostram "Jogo aberto, aguardando sessão" (RN-22). Enquanto os eventos não existem, a leitura faz polling de 10 ms e procura os eventos uma vez por segundo; quando aparecem, passa a segui-los na mesma conexão (RN-31). Cada procura sem sucesso aloca ~96 B (exceção ao ADR-002, limitada a uma por segundo e só sem os eventos); com os eventos, a espera não aloca. Testes em `LmuConnectionTests` e `TelemetryPumpTests`; falta conferir no jogo a passagem do menu para a pista.
- **Layout incompatível (RN-23):** o jogo publica a versão dele (`gameVersion`), mas não uma versão do layout. Por isso o adaptador confere:
  - **Tamanho:** ao conectar, o `LMU_Data` precisa ter exatamente 327.680 bytes, que é o layout (324.824) arredondado para a página de 4 KB, do jeito que o Windows informa. Uma diferença menor que o resto da página passa, e aí só as invariantes a detectam.
  - **Invariantes do SDK, por 10 frames seguidos:**
    - `activeVehicles` e `mNumVehicles` até 104;
    - `playerVehicleIdx` menor que `activeVehicles` quando há carro do jogador;
    - `mGamePhase` de 0 a 9;
    - `mInRealtime` 0 ou 1.

  Um frame plausível zera a contagem. Quando o layout é incompatível, o Painel e o tray mostram "versão do jogo incompatível". Se a recusa foi pelo tamanho, o app tenta conectar de novo a cada 1 s, o que custa microssegundos e não lê nada. Se foi pelas invariantes, só tenta de novo depois de 30 s. O aviso some com o primeiro dado novo, quando o jogo é desligado em Jogos ou quando o jogo fecha. Depois de uma recusa pelas invariantes, o fechamento do jogo só é percebido na tentativa seguinte, até 30 s depois; se o jogo reconectar parado no menu, ele continua até chegar dado novo.
  - **Testes:** memória sintética em `LmuConnectionTests` e loop em `TelemetryPumpTests`.
  - **Pendente:** validar no jogo as transições de sessão (R-02 de `docs/reviews/REVIEW-T-13-2026-12-01-round5.md`), registrando a capacidade do `LMU_Data` e os valores de `playerHasVehicle` e `playerVehicleIdx` fora do carro.
