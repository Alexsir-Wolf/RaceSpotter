# Plano técnico 001: RaceSpotter

- **Spec:** [spec.md](spec.md)
- **Status:** rascunho para revisão

## 1. Stack

| Camada | Escolha | Por quê |
|---|---|---|
| Runtime | .NET 10 LTS, **NativeAOT**, x64 | Startup rápido, executável único sem runtime (RNF-08/09) e sem JIT durante a corrida |
| UI | Avalonia 12, interface montada em código C# (sem XAML) | Compatível com AOT, sem compilador de XAML nem reflexão; a janela é descarregada durante a corrida |
| Serialização | System.Text.Json com source generator | Compatível com AOT; sem reflexão |
| Opus | Concentus (C# puro) | Sem DLL nativa; usado só no carregamento e no PackTool |
| Saída de áudio | WASAPI shared, orientado a evento, buffer de 10 ms | Atende RNF-01/07. A implementação sai do spike S-01 |
| TTS | Piper, executado como processo externo só no PackTool | Offline e grátis; o app nunca roda TTS |
| Testes | xUnit v3 na Microsoft.Testing.Platform, BenchmarkDotNet | O `dotnet test` do .NET 10 exige a MTP |
| Instalação e atualização | Velopack | `Setup.exe` único que inclui o exe AOT e as DLLs nativas do Avalonia; instala sem admin e se atualiza com deltas pequenos, o que importa quando um jogo muda o layout da telemetria |

## 2. Estrutura da solução

```
RaceSpotter/
  src/
    RaceSpotter.Core/          domínio puro, sem dependências: frame, motor do spotter, eventos
    RaceSpotter.Telemetry/     ITelemetrySource + adaptadores AMS2, ACC, iRacing, LMU + detecção do jogo
    RaceSpotter.Audio/         carga de pacote, mixer, DSP de rádio, saída WASAPI
    RaceSpotter.Localization/  catálogo de frases e textos da UI
    RaceSpotter.Runtime/       pipeline: threads, ring buffers, ciclo de vida, configurações
    RaceSpotter.App/           Avalonia: tray, telas de configuração
  tools/
    RaceSpotter.PackTool/      CLI: validate | build | tts (Piper) | normalize
    RaceSpotter.Recorder/      grava frames brutos de telemetria para replay
  tests/
    RaceSpotter.Core.Tests/    cenários de geometria e de replay
    RaceSpotter.Telemetry.Tests/
    RaceSpotter.Benchmarks/
  catalog/                     frases por chave e por locale (JSON)
  packs/                       pacotes de voz de exemplo (fora do git se forem grandes; publicados em Releases)
  docs/
```

**Regra de dependência:** `Core` não depende de nada. `Telemetry`, `Audio` e `Localization` dependem só de `Core`. `Runtime` compõe essas camadas, e `App` depende de `Runtime`.

## 3. Pipeline em tempo real

```
[Thread Telemetria, prioridade AboveNormal]
   espera: evento do iRacing | waitable timer de alta resolução (60–100 Hz)
   adaptador.Read(ref TelemetryFrame)        ← cópia versionada do MMF para struct pré-alocada
   engine.Update(in frame, now)              ← geometria + máquina de estados
   eventos → SpscRing<SpotterEvent>          ← sem lock, sem alocação

[Thread Áudio, MMCSS "Pro Audio"]
   callback WASAPI a cada 10 ms
   consome o SpscRing → resolve chave → escolhe variação → toca PCM da memória
   spotter interrompe a fala atual no próximo buffer (≤ 10 ms, RNF-07)
   DSP de rádio por amostra se o pacote tiver radioPrerendered=false

[Thread UI]   Avalonia; lê um snapshot de estado a 4 Hz só com a janela aberta
```

**Regras do caminho crítico (RNF-05/06):**
- Usar `struct`, `Span<T>`, `fixed` e arrays pré-alocados (máximo de 128 carros).
- Proibido no caminho crítico: LINQ, closures, boxing, `string`, `async` e logging com alocação.
- O log usa um ring buffer de structs, drenado por uma thread de baixa prioridade.
- `GCSettings.LatencyMode = SustainedLowLatency` durante a sessão.
- Um teste de benchmark falha se `Allocated > 0` em `engine.Update` e em `adapter.Read`.

## 4. Núcleo: motor do spotter

Implementação própria, escrita do zero, seguindo a spec (RF-01..08):

```csharp
public struct CarSample { public int Id; public float X, Z, Yaw; public float Speed; public bool InPit, Valid; }
public struct TelemetryFrame { public long TimestampTicks; public int PlayerIndex; public int Count;
                               public SessionFlags Flags; public float CarLength, CarWidth;
                               public NativeSideHint SideHint;   // iRacing CarLeftRight
                               public CarSample[] Cars; }        // pré-alocado
```

- **Estado por rival** em um array indexado pelo `Id` do jogo (slot): última posição, timestamp, velocidade filtrada e lado. Isso corrige o bug do cache indexado pela posição na lista.
- **A velocidade relativa** vem do jogo quando disponível; senão é estimada por Δposição/Δt real, não por janela fixa de 0,2 s.
- **Confirmação de overlap:** `overlap_confirm_ms`, padrão 0; vamos ajustar com replay.
- **Heading do rival:** quando o adaptador fornecer, a sobreposição usa a projeção no eixo do jogador e considera a diferença de ângulo.
- **Máquina de estados:** tabela explícita (estado × entrada → estado, evento, atraso), com estes tempos padrão, todos configuráveis: clear 150 ms (oval 500 ms), still there 3 s, de 1 para 3-wide 0,5 s, expiração de 1 s/2 s.
- **Modo nativo do iRacing:** `SideHint` alimenta a mesma máquina de estados.
- **Constantes** ficam num `SpotterOptions` imutável, trocado de forma atômica quando a configuração muda.

## 5. Telemetria: adaptadores

Contrato:

```csharp
public interface ITelemetrySource : IDisposable {
    GameId Game { get; }
    bool TryConnect();
    WaitHandle? DataReadyHandle { get; }   // iRacing; null = usar timer
    ReadResult Read(ref TelemetryFrame frame);
}
```

- **Leitura do MMF:** `MemoryMappedFile.OpenExisting` + `AcquirePointer`, com leitura direta de structs `[StructLayout(Sequential, Pack=…)]`. Os layouts vêm da documentação e dos headers oficiais de cada jogo. A fonte e a licença de cada um ficam registradas em `docs/telemetry/<jogo>.md` na tarefa do adaptador.
- **Consistência por jogo:**

| Jogo | Fonte oficial do layout | Consistência |
|---|---|---|
| AMS2 | header de shared memory distribuído pela Reiza (formato pCARS2) | `mSequenceNumber` par/ímpar (tenta de novo se mudar durante a cópia) |
| ACC | documentação de shared memory da Kunos | `packetId` de physics e graphics |
| iRacing | iRacing SDK (irsdk) | evento + triple buffer do irsdk (`tickCount`) |
| LMU | headers de shared memory distribuídos com o jogo | lock `LMU_SharedMemoryLockData` |

- **Detecção do jogo:** consulta 1 Hz aos processos (nomes definidos em cada adaptador) com `EnumProcesses` (sem WMI), seguida de `TryConnect`.
- **Campos por jogo** (posição, yaw, velocidade, pit, dimensões, heading do rival): o mapeamento fino é feito na tarefa de cada adaptador e documentado em `docs/telemetry/<jogo>.md`.

## 6. Áudio e voz

### Formato do pacote (`*.rspack`, um zip)

```json
{
  "id": "ptbr-piper-faber", "name": "Faber (TTS)", "locale": "pt-BR",
  "type": "tts", "version": "1.0.0", "radioPrerendered": false,
  "sampleRate": 48000, "loudnessLufs": -16,
  "phrases": { "spotter.car_left": ["car_left_1.opus", "car_left_2.opus"] }
}
```

- **No carregamento** (em segundo plano), cada Opus é decodificado para `float[]` PCM 48 kHz mono e os buffers ficam num pool imutável. Tocar é só copiar amostras.
- **Variação:** sorteio sem repetir a última, com `Random` próprio do áudio (sem alocação).
- **Fallback (RF-12):** resolvido **no carregamento**, gerando uma tabela chave → buffers. Em tempo real não há busca.
- **DSP de rádio (RF-13):** passa-faixa biquad de 300 a 3400 Hz, compressor simples, soft clip e ruído de fundo opcional. Fica em uma única struct `RadioFx`, processada em blocos `Span<float>`.
- **Bips:** os clipes `fx.start`/`fx.end` vêm do pacote ou do padrão do app.
- **Pacote humano:** os mesmos manifesto e chaves. O locutor grava a partir de um roteiro gerado pelo PackTool (`packtool script --locale pt-BR` gera uma lista de chaves e frases), e `packtool build` monta o pacote a partir dos WAVs.

### Catálogo (`catalog/spotter.json`)

```json
{ "spotter.car_left": { "pt-BR": ["Carro à esquerda", "Esquerda"], "en": ["Car left"] } }
```

### PackTool

| Comando | O que faz |
|---|---|
| `tts` | chama o `piper.exe` (processo externo) com o modelo pt-BR e gera os WAVs |
| `normalize` | normaliza para −16 LUFS |
| `build` | codifica em Opus e monta o `.rspack` |
| `validate` | aponta as chaves ausentes e verifica a cobertura em relação ao catálogo (RF-15) |

## 7. UI (Avalonia)

Design aprovado: [RaceSpotter — Interface](https://claude.ai/artifact/VPoA1GaWRj1ir8HSBHE69i) (Painel, Jogos, Spotter, Voz e idioma, Áudio e rádio, menu do tray).

- **Tray** com status (jogo conectado e pacote ativo) e ações de ligar/desligar spotter e de testar a voz.
- **Janela de configurações:** jogo/perfil, pacote de voz, idioma da UI, dispositivo de saída, volume, tempos do spotter e efeito de rádio.
- **Textos da UI** em `Localization`, por JSON, com troca de idioma em tempo real (RF-16).
- Ao fechar a janela, a árvore visual é descartada e o app volta só para o tray.

## 8. Testes e medição

- **Core:**
  - cenários próprios de geometria (por trás, pela frente, três lado a lado, fila indiana, pit);
  - cenários de replay (`.rsrec` gerado pelo Recorder) com sequência de eventos esperada (CA-01);
  - teste de troca de ordem da lista de carros (CA-02).
- **Benchmarks:**
  - `engine.Update` com 64 carros: alvo < 5 µs e 0 B alocados;
  - `adapter.Read` por jogo;
  - latência fim a fim instrumentada do evento até o buffer WASAPI (RNF-01/07).
- **CI no GitHub Actions:** build, testes, `dotnet publish -p:PublishAot=true` sem warnings de trimming/AOT e benchmarks curtos em PR.

## 9. Riscos e mitigação

| Risco | Mitigação |
|---|---|
| NAudio/COM com NativeAOT | Spike **S-01**: comparar o NAudio em AOT com interop próprio via `[GeneratedComInterface]`. O que passar sem warnings e com ≤ 10 ms vence |
| Licença do Piper e das vozes | O Piper roda só no PackTool, como processo externo (o app não linka). Conferir a licença de cada modelo de voz antes de distribuir o pacote |
| Layouts de MMF mudando com updates dos jogos | Validar o tamanho e a versão de cada struct no `TryConnect`; se não bater, avisar o usuário em vez de ler lixo |
| Falta de máquina e jogos para testar os 4 títulos | Recorder + replay; o teste manual por jogo fica com você |
| Avalonia em AOT (bindings) | Interface em código, sem bindings por reflexão; publicar com AOT no CI desde a primeira tela |

## 10. Fases

| Fase | Entrega |
|---|---|
| F0 | Repositório, solução, CI e publicação AOT de um "hello tray" |
| F1 | Core: motor do spotter, testes e benchmarks |
| F2 | Recorder + adaptador AMS2; depois ACC, LMU e iRacing |
| F3 | Spike S-01, saída de áudio, mixer, DSP de rádio e carga de pacote |
| F4 | Catálogo pt-BR/en, PackTool e pacotes Piper pt-BR e en |
| F5 | UI Avalonia: tray, configurações e localização |
| F6 | Validação de desempenho (CA-05), testes manuais por jogo e release 0.1.0 |
