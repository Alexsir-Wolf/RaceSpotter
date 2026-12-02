# Review: T-14 — Fatia de status "aguardando sessão" e reabertura dos eventos do LMU (round 4)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md`
> **SPEC-UI de referência:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md`
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-02
> **Round:** 4
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O commit `7980b60` aplica a correção sugerida no round 3:
- `ServiceStatus.Of` agora monta o status com um único `new(...)` e usa `pump?.X ?? padrão` (`SpotterService.cs:41-52`);
- o teste do serviço parado passa valores fora do padrão e confere os 11 campos (`StatusTextTests.cs:91-104`).

Reaplicados, quatro dos cinco sobreviventes do round 3 morreram (P01r, P03r, P04r e P05r). As dez mutações novas no construtor unificado (Q01 a Q10) e as de regressão no restante do diff também morreram. A linha de base ficou verde: 154/154, com 0 aviso de build.

Um mutante ainda sobrevive (R-01). O P02r troca o repasse de `spotterEnabled` pela constante `false` (`SpotterService.cs:47`) e passa porque os dois únicos testes que conferem `SpotterEnabled` usam `spotterEnabled: false`. A variante com a constante `true` morre, e isso confirma o diagnóstico. É código novo do diff, então o item é Bloqueante. A correção custa uma linha.

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 1 |
| Importante | 0 |
| Sugestão   | 0 |
| **Total**  | **1** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras implementadas (RN) | RN-22, RN-31 | RN-22, RN-31 | ⚠️ RN-22: os três estados são discriminados, mas `ServiceStatus.Of` repassa `SpotterEnabled` sem discriminação (R-01) |
| Cenários validados (CA) | CA-20 | CA-20 coberto no adaptador, no pump, no serviço e no texto | ✅ |
| Decisões base (ADR) | ADR-002, ADR-003 | As duas respeitadas | ✅ |
| Critérios de aceite da tarefa | 2 | 2 atendidos, com testes que discriminam | ✅ |
| Telas e estados (UI) | UI-01 (aguardandoSessao), UI-02 (aguardandoSessao) | os dois | ✅ |
| Testes prometidos | Unit (CA-20) + Manual | Unit entregue; o Manual é o ponto de validação humana do plano (`PLAN-001:916`) | ⚠️ manual pendente, como previsto |

---

## Contexto da implementação

### Stack detectada

- Desktop .NET 10 com NativeAOT (C#), com `TreatWarningsAsErrors` e `EnforceCodeStyleInBuild` (`Directory.Build.props`)
- UI em Avalonia 12, montada em código, sem XAML
- Testes em xUnit v3 sobre Microsoft.Testing.Platform
- **Fonte:** proposta arquitetural (seção 6.2) e os `.csproj`

### Padrões específicos aplicados (lidos do projeto)

> ⚠️ O repositório **não tem `CLAUDE.md`** (lacuna). Os padrões abaixo foram observados no código e nos artefatos, mas não estão declarados. O piso de segurança foi aplicado, sem achados.

- Caminho crítico sem alocação (ADR-002), com o padrão `*_nao_aloca_memoria` (`LmuConnectionTests.cs:392`).
- Testes de cenário com o nome `CA_XX_*`.
- A coleção xUnit `UiText` roda sem paralelismo para os testes que mexem no idioma global (`StatusTextTests.cs:8`).
- Os testes do LMU usam memória sintética com nomes por GUID.

### Escopo do diff

- **Arquivos modificados:** 19 (8 de docs, incluindo os relatórios dos rounds 1 a 3; 7 de código; 4 de teste)
- **Linhas adicionadas/removidas:** +1221 / -78. O round 4 sozinho (`7980b60`) tem +25 / -16 em 2 arquivos.
- **Commits:** 7. O `check_commit` deu 0 erro e 0 aviso em todos.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — O repasse de `spotterEnabled` em `ServiceStatus.Of` não é discriminado (P02r sobreviveu)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-22 (montagem do status); UI-01 (item "Spotter ativo" com marcação, `UI-01.desligado`)
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:47` (`spotterEnabled,`); as asserções fracas ficam em `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:82` e `:101` (`Assert.False(status.SpotterEnabled);`)
- **Descrição:** com `spotterEnabled,` trocado por `false,` na linha 47, a suíte do Runtime continuou 49/49, em duas execuções. Os dois testes que conferem o campo chamam `ServiceStatus.Of(..., spotterEnabled: false, ...)` (`StatusTextTests.cs:76` e `:92`), então a constante `false` produz o mesmo resultado que o repasse. As chamadas com `spotterEnabled: true` (`:45` e `:106`) não conferem o campo. A variante oposta (`true,`) morreu nos dois testes de campos.

  O impacto seria visível: o tray liga a marcação de "Spotter ativo" a esse campo (`src/RaceSpotter.App/App.cs:163`). Com a mutação, o item ficaria sempre desmarcado.
- **Por que é Bloqueante:** mutante sobrevivente em código novo do diff.
- **Sugestão de correção:** num dos dois testes de campos, passar `spotterEnabled: true` e conferir `Assert.True(status.SpotterEnabled)`, mantendo `false` no outro. A mesma regra vale para qualquer booleano repassado: os testes precisam cobrir os dois valores.

### 🟡 Importantes

Nenhum.

### 🟢 Sugestões

Nenhuma.

---

## Cobertura por RN (Implementa)

### RN-22 — O status mostrado na interface distingue estes estados: aguardando um jogo, jogo aberto aguardando a sessão, e conectado com a frequência dos dados.

- **Como foi implementada:**
  - o adaptador marca `IsAwaitingSession = telemetry.ActiveVehicles == 0` (`LmuTelemetrySource.cs:192`) e limpa o valor no `Disconnect` (`:228`);
  - o pump copia o valor a cada leitura (`TelemetryPump.cs:134`) e o zera ao desconectar (`:213`);
  - `ServiceStatus.Of` monta o status num único construtor, com padrões para o serviço parado (`SpotterService.cs:41-52`);
  - o `StatusText` dá prioridade a "aguardando sessão" sobre "conectado", sem a frequência (`StatusText.cs:31-35`);
  - o texto existe em pt-BR e em en (`UiText.cs:21`, `:106`).
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:41-52`; `src/RaceSpotter.Runtime/StatusText.cs:31-41`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:50`); `Assert.Equal(3, status.FramesPerSecond);` e `Assert.Equal("Conectado ao LeMansUltimate · 3 Hz", ...)` (`StatusTextTests.cs:63-64`); no serviço parado, `Assert.Equal(GameId.None, status.Game); Assert.False(status.Connected); Assert.Equal(0, status.FramesPerSecond);` (`StatusTextTests.cs:94-98`); `Assert.True(source.IsAwaitingSession);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:301`); `Assert.True(_pump.AwaitingSession);` (`tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:143`)
- **Status:** ⚠️ Os três estados estão implementados e discriminados nos dois caminhos (com pump e parado). O construtor ainda repassa `SpotterEnabled` sem discriminação (R-01).

### RN-31 — O spotter roda a ≥ 60 Hz ou na frequência que o jogo publica. No iRacing, acompanha o evento do SDK.

- **Como foi implementada:** sem os eventos, `WaitForData` procura os eventos no máximo uma vez por intervalo e só com a fonte conectada (`LmuTelemetrySource.cs:142-149`); a abertura é incremental, com `??=` (`:291-293`), na mesma conexão; com os eventos, a espera segue `hold` e `data`, sem polling (`:157`).
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:142-157`
- **Asserção:** `Assert.True(source.UsesGameEvents);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:335`); `Assert.True(source.IsAwaitingSession);`, que só passa sem reconectar (`LmuConnectionTests.cs:339`); `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`); `Assert.False(source.UsesGameEvents);` e `Assert.True(source.UsesGameEvents);` na fronteira do relógio injetado (`LmuConnectionTests.cs:384`, `:388`)
- **Status:** ✅ Implementada e discriminada (G06, G07, G08 e G10 mortos).

---

## Cobertura por CA (Valida)

### CA-20 — Jogo aberto no menu

- **Teste:** `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:29` e `:38`; `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:136` e `:154`; `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:293` e `:318`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` sobre um status montado por `ServiceStatus.Of(pump, ...)` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:50`); `Assert.Equal("Conectado ao LeMansUltimate · 3 Hz", ...)` (`StatusTextTests.cs:64`); `Assert.True(source.IsAwaitingSession);` (`LmuConnectionTests.cs:339`); `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`); `Assert.Equal(ReadResult.NewData, source.Read(_frame));` (`LmuConnectionTests.cs:349`)
- **Cobre o cenário Gherkin completo?** Sim, até a camada Runtime:
  - **Dado** (LMU no menu, memória zerada): ✅ `LmuConnectionTests.cs:328-329`.
  - **Então** (mostra "Jogo aberto, aguardando sessão", não "Conectado" a 0 Hz): ✅ `StatusTextTests.cs:50`; na pista, a frequência real chega ao texto (`:63-64`).
  - **E** (ao entrar na pista, segue os eventos sem polling): ✅ `LmuConnectionTests.cs:339`, `:342`.
  - **Quando olho o Painel:** a camada App (Avalonia) não tem projeto de teste. Fica para a validação manual prevista em `PLAN-001:916`.
- **Status:** ✅

---

## Sensor de discriminação

- **Profundidade:** completa, com 27 mutações distintas e 1 repetição de confirmação: os 5 sobreviventes do round 3 reaplicados no construtor unificado; 10 mutações no código que mudou neste round (Q01 a Q10); 12 mutações de regressão no `StatusText`, no pump e no adaptador do LMU (o G09 não compilou e foi trocado por G09b e G09c).
- **Isolamento:** worktree destacada em `D:\Projetos\rs-sensor-t14r4`, fora da árvore do repositório. Cada mutação foi aplicada só na worktree, conferida com `git diff`, compilada em Debug e desfeita antes da seguinte. O `git status --porcelain` de `D:\Projetos\RaceSpotter` ficou vazio antes e depois. A worktree foi removida e o `git worktree prune` rodou.
- **Linha de base:** verde, 154/154 (Runtime 49, Telemetry 52, Core 22, Audio 31), com 0 aviso de build. Cada mutante rodou o projeto de teste do código mutado, com timeout de 120 s.
- **Resultado:** 26/27 mortos.

| # | Arquivo:linha | Mutação aplicada | Morto? |
|---|---|---|---|
| P01r | `src/RaceSpotter.Runtime/SpotterService.cs:48` | `pausedUntil` → `null` | ✅ Morto (os dois testes de campos) |
| P02r | `src/RaceSpotter.Runtime/SpotterService.cs:47` | `spotterEnabled` → `false` | ❌ Sobreviveu (49/49, repetido 2×) → R-01 |
| P02r-true | `src/RaceSpotter.Runtime/SpotterService.cs:47` | `spotterEnabled` → `true` (controle) | ✅ Morto (os dois testes de campos) |
| P03r | `src/RaceSpotter.Runtime/SpotterService.cs:49` | `voicePackName` → `null` | ✅ Morto (os dois testes de campos) |
| P04r | `src/RaceSpotter.Runtime/SpotterService.cs:50` | `audioError` → `null` | ✅ Morto (os dois testes de campos) |
| P05r | `src/RaceSpotter.Runtime/SpotterService.cs:45-46` | `announcedLeft` ↔ `announcedRight` | ✅ Morto (os dois testes de campos) |
| Q01 | `src/RaceSpotter.Runtime/SpotterService.cs:42` | `?? GameId.None` → `?? GameId.LeMansUltimate` | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| Q02 | `src/RaceSpotter.Runtime/SpotterService.cs:43` | `?? false` → `?? true` (Connected) | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| Q03 | `src/RaceSpotter.Runtime/SpotterService.cs:44` | `?? 0` → `?? 1` (FramesPerSecond) | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| Q04 | `src/RaceSpotter.Runtime/SpotterService.cs:51` | `?? GameId.None` → `?? GameId.LeMansUltimate` (IncompatibleGame) | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| Q05 | `src/RaceSpotter.Runtime/SpotterService.cs:52` | `?? false` → `?? true` (AwaitingSession) | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| Q06 | `src/RaceSpotter.Runtime/SpotterService.cs:52` | `pump?.AwaitingSession` → `pump?.Connected` | ✅ Morto (`CA_20_status_do_servico_leva_o_aguardando_sessao_do_loop_ate_o_texto`) |
| Q07 | `src/RaceSpotter.Runtime/SpotterService.cs:43` | `pump?.Connected` → `pump?.AwaitingSession` | ✅ Morto (`CA_20_status_do_servico_...`) |
| Q08 | `src/RaceSpotter.Runtime/SpotterService.cs:42` | `pump?.Game` → `pump?.IncompatibleGame` | ✅ Morto (`CA_20_status_do_servico_...`) |
| Q09 | `src/RaceSpotter.Runtime/SpotterService.cs:51` | `pump?.IncompatibleGame` → `pump?.Game` | ✅ Morto (2 testes) |
| Q10 | `src/RaceSpotter.Runtime/SpotterService.cs:44` | `pump?.FramesPerSecond ?? 0` → `0` | ✅ Morto (`CA_20_status_do_servico_...`) |
| G01 | `src/RaceSpotter.Runtime/StatusText.cs:31` | `&&` → `\|\|` | ✅ Morto (3 testes) |
| G02 | `src/RaceSpotter.Runtime/TelemetryPump.cs:134` | `_source.IsAwaitingSession` → `false` | ✅ Morto (3 testes `CA_20_*`) |
| G03 | `src/RaceSpotter.Runtime/TelemetryPump.cs:213` | `_awaitingSession = false;` removido do `Disconnect` | ✅ Morto (`CA_20_aguardando_sessao_apaga_ao_desconectar`) |
| G04 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:192` | `ActiveVehicles == 0` → `< 0` | ✅ Morto (3 testes) |
| G05 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:228` | `IsAwaitingSession = false;` removido do `Disconnect` | ✅ Morto (`CA_20_memoria_zerada_do_menu_fica_aguardando_sessao`) |
| G06 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:148` | `OpenEvents();` removido da procura | ✅ Morto (3 testes) |
| G07 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:142` | `>= _nextEventProbe` → `> _nextEventProbe` | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |
| G08 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:142` | `IsConnected &&` removido | ✅ Morto (`Fonte_desconectada_nao_abre_os_eventos`) |
| G09b | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:195` | `return ReadResult.NoNewData;` removido do ramo "aguardando sessão" | ✅ Morto (3 testes) |
| G09c | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:193` | `if (IsAwaitingSession)` → `if (!IsAwaitingSession)` | ✅ Morto (5 testes) |
| G10 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:147` | `_nextEventProbe = ...` removido (procura a cada espera) | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |

*A cor do ponto no Painel (`DashboardPage.cs:49-50`) não foi mutada, porque a camada App não tem projeto de teste. Ela fica para a validação manual.*

---

## Cobertura por UI (Telas)

### UI-01 — Menu do tray

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.aguardandoSessao`: primeira linha e tooltip | Sim | ✅ | `src/RaceSpotter.App/App.cs:159`, `:161` e `:175`; texto em `src/RaceSpotter.Localization/UiText.cs:21` |

### UI-02 — Painel

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.aguardandoSessao`: linha de status sem "0 Hz" | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:51` e `src/RaceSpotter.Runtime/StatusText.cs:31-35` |
| `.aguardandoSessao`: ponto cinza | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:49-50` |
| `.aguardandoSessao`: cartão "Desempenho" mostra a frequência | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:57`; `docs/prototype/SPEC-UI-001-spotter-por-voz.md:127` |

---

## Verificação da Decisão Arquitetural

### ADR-002 — Pipeline em tempo real com threads dedicadas e zero alocação

- **Implementação:** a parte nova do `Read` só grava um `bool` (`LmuTelemetrySource.cs:192`); a exceção da procura (~96 B, no máximo uma vez por intervalo e só sem os eventos) está registrada no código (`:145-146`) e em `docs/telemetry/lmu.md:45`; `ServiceStatus.Of` roda na thread da UI, fora do caminho crítico.
- **Evidência:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:410` (`Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);`)
- **Conformidade:** ✅

### ADR-003 — Um adaptador de telemetria por jogo, lendo memória compartilhada

- **Implementação:** o contrato ganhou `IsAwaitingSession`; o adaptador do LMU deriva o estado da memória; o pump trata o contrato de forma genérica; o ADR registra que, sem frame, o estado vem da fonte.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:42`; `docs/architecture/proposta-arquitetural.md:167`
- **Conformidade:** ✅

---

## Notas ao processo (não-findings)

- **CLAUDE.md ausente:** os padrões observados continuam sem declaração. Vale gerar um `CLAUDE.md` na raiz, incluindo um padrão que este round mostrou: num teste de repasse, cada booleano precisa ser exercitado com os dois valores.
- **Plano:** ao registrar este round, o campo `Bloqueio` da T-14 deve passar a apontar para `R-01 (REVIEW-T-14-2026-12-02-round4)`. A validação manual no LMU real continua prevista em `PLAN-001:916`.
- **Escopo do sensor entre rounds:** o repasse de `spotterEnabled` no caminho com pump existe desde o round 1. A unificação não criou o problema; tornou-o visível, porque os dois testes de campos passam pelo mesmo repasse e os dois usam `false`.
- **Contrato `ITelemetrySource`:** a interface ganhou um membro, mas é um contrato interno da solução, sem consumidor externo. Não é uma porta de mão única não declarada.

---

## Round anterior

Comparação com `REVIEW-T-14-2026-12-02-round3.md` (round 3, ⛔ Bloqueado). Os `R-XX` da coluna abaixo são do round anterior.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round 3): o ramo "serviço parado" de `ServiceStatus.Of` repassava campos sem asserção (P01 a P05 sobreviveram) | ⚠️ Resolvido em parte | A duplicação acabou: há um único `new(...)` com `pump?.X ?? padrão` (`SpotterService.cs:41-52`), e o teste do serviço parado confere os 11 campos com valores fora do padrão (`StatusTextTests.cs:91-104`). P01r, P03r, P04r e P05r morreram, assim como Q01 a Q10. O P02r continua sobrevivendo, porque o valor escolhido para o teste é justamente `false`. Ver R-01 deste round. |

---

## Conclusão

O round 4 resolveu a causa estrutural do round 3: os repasses agora vivem num lugar só, e os padrões do serviço parado têm asserção. 26 das 27 mutações morreram. Falta um único ajuste de teste: exercitar `SpotterEnabled` com `true` em pelo menos uma asserção.

**Próximos passos sugeridos:**
- Endereçar R-01 e rodar o round 5 com o P02r reaplicado.
- Depois do merge, validar no LMU real a passagem do menu para a pista (`PLAN-001:916`).
