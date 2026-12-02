# Review: T-14 — Fatia de status "aguardando sessão" e reabertura dos eventos do LMU (round 5)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md`
> **SPEC-UI de referência:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md`
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-02
> **Round:** 5
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O commit `b30cf4b` resolve o R-01 do round 4. O teste do serviço parado passa a usar `spotterEnabled: true` e confere `Assert.True(status.SpotterEnabled)` (`StatusTextTests.cs:92` e `:101`), e o teste do aviso de layout continua com `false` (`:76` e `:82`). Reaplicado, o P02r morreu, assim como o controle com `true` e a negação. Os outros repasses, as constantes booleanas do construtor e as regressões no pump e no `StatusText` também morreram. A linha de base está verde: 154/154, com 0 aviso.

Com a profundidade completa, o sensor achou um sobrevivente novo no adaptador do LMU (R-01). `UsesGameEvents` exige os **dois** eventos (`_holdEvent is not null && _dataEvent is not null`, `LmuTelemetrySource.cs:90`). Trocar o `&&` por `||`, ou deixar só um dos operandos, mantém a suíte verde. A causa é o helper `CreateGameEvents` (`LmuConnectionTests.cs:491-497`), que sempre cria os dois eventos juntos. Esse código é novo no diff e existe desde o round 1; os rounds anteriores não aplicaram essa mutação. Pela regra, o item é Bloqueante.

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
| Regras implementadas (RN) | RN-22, RN-31 | RN-22, RN-31 | ⚠️ RN-22 discriminada por completo. RN-31: a condição "os dois eventos existem" não é discriminada (R-01) |
| Cenários validados (CA) | CA-20 | CA-20 coberto no adaptador, no pump, no serviço e no texto | ✅ |
| Decisões base (ADR) | ADR-002, ADR-003 | As duas respeitadas | ✅ |
| Critérios de aceite da tarefa | 2 | 2 atendidos | ⚠️ "eventos abertos quando aparecem" só é testado com os dois eventos criados juntos (R-01) |
| Telas e estados (UI) | UI-01 (aguardandoSessao), UI-02 (aguardandoSessao) | os dois | ✅ |
| Testes prometidos | Unit (CA-20) + Manual | Unit entregue; o Manual é o ponto de validação humana do plano (`PLAN-001:916`) | ⚠️ manual pendente, como previsto |

---

## Contexto da implementação

### Stack detectada

- Desktop .NET 10 com NativeAOT (C#), com `TreatWarningsAsErrors` e `EnforceCodeStyleInBuild`
- UI em Avalonia 12, montada em código, sem XAML
- Testes em xUnit v3 sobre Microsoft.Testing.Platform
- **Fonte:** proposta arquitetural (seção 6.2) e os `.csproj`

### Padrões específicos aplicados (lidos do projeto)

> ⚠️ O repositório **não tem `CLAUDE.md`** (lacuna). Os padrões abaixo foram observados no código e não estão declarados. O piso de segurança foi aplicado, sem achados.

- Caminho crítico sem alocação (ADR-002), com o padrão `*_nao_aloca_memoria` (`LmuConnectionTests.cs:392`).
- Testes de cenário com o nome `CA_XX_*`.
- A coleção xUnit `UiText` roda sem paralelismo (`StatusTextTests.cs:8`).
- Os testes do LMU usam memória sintética com nomes por GUID (`LmuConnectionTests.cs:29`).

### Escopo do diff

- **Arquivos modificados:** 20 (9 de docs, incluindo os relatórios dos rounds 1 a 4; 11 de código e teste)
- **Linhas adicionadas/removidas:** +1456 / -78 no total; +487 / -69 em `src` e `tests`. O round 5 sozinho (`b30cf4b`) tem +2 / -2 em 1 arquivo de teste.
- **Commits:** 9. O `check_commit` deu 0 erro e 0 aviso em todos.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — A exigência dos dois eventos em `UsesGameEvents` não é discriminada (L04, L05, L05b e L10 sobreviveram)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-31, CA-20 ("ao entrar na pista a leitura passa a seguir os eventos do jogo, sem polling"), ADR-003
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90` (`internal bool UsesGameEvents => _holdEvent is not null && _dataEvent is not null;`); a lacuna de teste está em `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:491-497` (`CreateGameEvents` sempre cria `Hold` e `Data` juntos).
- **Descrição:** quatro mutações na mesma regra mantiveram a suíte do Telemetry em 52/52:
  - `&&` → `||` (L04), confirmada em execuções extras;
  - só `_holdEvent is not null` (L05);
  - só `_dataEvent is not null` (L05b);
  - a procura em `WaitForData` só quando `_holdEvent is null` (L10, `:148`).

  Todos os testes que criam eventos usam o helper que cria os dois ao mesmo tempo. Um teste descartável, só na worktree do sensor, criou apenas o evento `Data` e conferiu `Assert.False(source.UsesGameEvents)`: passou no código original e falhou sob L04, então o mutante não é equivalente.

  Com o L04 em produção, o efeito seria real: se o jogo criar um evento antes do outro e a procura cair entre as duas criações, `UsesGameEvents` vira `true` e a procura para (`:142`); `WaitForData` chamaria `WaitOne` num handle nulo (`:157`), e o segundo evento nunca seria aberto.
- **Por que é Bloqueante:** mutante sobrevivente em código novo do diff.
- **Sugestão de correção:** num teste do adaptador, criar só um dos eventos, esperar e conferir que a fonte continua em polling (`Assert.False(source.UsesGameEvents)`) e que `WaitForData` retorna sem exceção; depois criar o segundo evento, esperar de novo e conferir `Assert.True(source.UsesGameEvents)` na mesma conexão.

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
  - `ServiceStatus.Of` monta o status num único construtor (`SpotterService.cs:41-52`);
  - o `StatusText` mostra "aguardando sessão" antes de "conectado", sem a frequência (`StatusText.cs:31-35`).
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:41-52`; `src/RaceSpotter.Runtime/StatusText.cs:31-41`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:50`); `Assert.Equal("Conectado ao LeMansUltimate · 3 Hz", StatusText.Line(status, Name, withRate: true));` (`StatusTextTests.cs:64`); `Assert.True(status.SpotterEnabled);` (`StatusTextTests.cs:101`) e `Assert.False(status.SpotterEnabled);` (`StatusTextTests.cs:82`); `Assert.True(source.IsAwaitingSession);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:301`); `Assert.False(_pump.AwaitingSession);` (`tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:165`)
- **Status:** ✅ Implementada e discriminada.

### RN-31 — O spotter roda a ≥ 60 Hz ou na frequência que o jogo publica. No iRacing, acompanha o evento do SDK.

- **Como foi implementada:** sem os eventos, `WaitForData` procura os eventos no máximo uma vez por intervalo e só com a fonte conectada (`LmuTelemetrySource.cs:142-149`); a abertura é incremental, com `??=` (`:291-293`), na mesma conexão; com os dois eventos, a espera segue `hold` e `data` (`:157`).
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90`, `:142-157`
- **Asserção:** `Assert.True(source.UsesGameEvents);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:335`); `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`); `Assert.False(source.UsesGameEvents);` e `Assert.True(source.UsesGameEvents);` na fronteira do relógio (`LmuConnectionTests.cs:384`, `:388`); `Assert.True(lockEvent.WaitOne(0));` (`LmuConnectionTests.cs:443`)
- **Status:** ⚠️ O caminho principal está discriminado. A exigência dos dois eventos não está (R-01).

---

## Cobertura por CA (Valida)

### CA-20 — Jogo aberto no menu

- **Teste:** `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:29` e `:38`; `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:136` e `:154`; `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:293` e `:318`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` sobre um status montado por `ServiceStatus.Of(pump, ...)` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:50`); `Assert.True(source.IsAwaitingSession);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:339`); `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`); `Assert.Equal(ReadResult.NewData, source.Read(_frame));` (`LmuConnectionTests.cs:349`)
- **Cobre o cenário Gherkin completo?** Sim, até a camada Runtime:
  - **Dado** (LMU no menu, memória zerada): `LmuConnectionTests.cs:328-329`.
  - **Então** (mostra "Jogo aberto, aguardando sessão", não "Conectado" a 0 Hz): `StatusTextTests.cs:50`; na pista, a frequência real chega ao texto (`:63-64`).
  - **E** (ao entrar na pista, segue os eventos sem polling): `LmuConnectionTests.cs:335-345`, com os dois eventos criados juntos. O caso em que um evento aparece antes do outro fica no R-01.
  - **Quando olho o Painel:** a camada App não tem projeto de teste. Fica para a validação manual (`PLAN-001:916`).
- **Status:** ✅ O cenário está coberto como foi escrito. A lacuna de borda está no R-01, ligada a RN-31.

---

## Sensor de discriminação

- **Profundidade:** completa, com 30 mutações: o P02r reaplicado, com o controle `true` e a negação; os outros quatro repasses reaplicados; as constantes booleanas do construtor (S02 a S06); as regressões no pump (T01 a T03), no `StatusText` (X01 a X04) e no adaptador do LMU (L01 a L10, mais L05b).
- **Isolamento:** worktree destacada em `D:\Projetos\rs-sensor-t14r5`, fora da árvore do repositório. Cada mutação foi aplicada só na worktree, conferida com `git diff`, compilada em Debug, rodada com `dotnet exec` e timeout de 120 s, e desfeita antes da seguinte. A worktree foi removida e o `git status --porcelain` de `D:\Projetos\RaceSpotter` ficou vazio antes e depois.
- **Linha de base:** verde, 154/154 (Runtime 49, Telemetry 52, Core 22, Audio 31), com 0 aviso, confirmada numa worktree nova ao final.
- **Resultado:** 26/30 mortos.

| # | Arquivo:linha | Mutação aplicada | Morto? |
|---|---|---|---|
| P02r | `src/RaceSpotter.Runtime/SpotterService.cs:47` | `spotterEnabled` → `false` | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| P02r-true | `src/RaceSpotter.Runtime/SpotterService.cs:47` | `spotterEnabled` → `true` | ✅ Morto (`Status_do_servico_leva_o_aviso_de_layout_do_loop`) |
| S01 | `src/RaceSpotter.Runtime/SpotterService.cs:47` | `spotterEnabled` → `!spotterEnabled` | ✅ Morto (2 testes) |
| P01r | `src/RaceSpotter.Runtime/SpotterService.cs:48` | `pausedUntil` → `null` | ✅ Morto (2 testes) |
| P03r | `src/RaceSpotter.Runtime/SpotterService.cs:49` | `voicePackName` → `null` | ✅ Morto (2 testes) |
| P04r | `src/RaceSpotter.Runtime/SpotterService.cs:50` | `audioError` → `null` | ✅ Morto (2 testes) |
| P05r | `src/RaceSpotter.Runtime/SpotterService.cs:45` | `announcedLeft` → `announcedRight` | ✅ Morto (2 testes) |
| S02 | `src/RaceSpotter.Runtime/SpotterService.cs:43` | `pump?.Connected ?? false` → `true` | ✅ Morto (2 testes) |
| S03 | `src/RaceSpotter.Runtime/SpotterService.cs:43` | `pump?.Connected ?? false` → `false` | ✅ Morto (`CA_20_status_do_servico_...`) |
| S04 | `src/RaceSpotter.Runtime/SpotterService.cs:52` | `pump?.AwaitingSession ?? false` → `true` | ✅ Morto (2 testes) |
| S05 | `src/RaceSpotter.Runtime/SpotterService.cs:52` | `pump?.AwaitingSession ?? false` → `false` | ✅ Morto (`CA_20_status_do_servico_...`) |
| S06 | `src/RaceSpotter.Runtime/SpotterService.cs:52` | `?? false` → `?? true` | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| T01 | `src/RaceSpotter.Runtime/TelemetryPump.cs:134` | `_source.IsAwaitingSession` → `true` | ✅ Morto (2 testes `CA_20_*`) |
| T02 | `src/RaceSpotter.Runtime/TelemetryPump.cs:134` | `_source.IsAwaitingSession` → `false` | ✅ Morto (3 testes `CA_20_*`) |
| T03 | `src/RaceSpotter.Runtime/TelemetryPump.cs:213` | `_awaitingSession = false` → `true` | ✅ Morto (`CA_20_aguardando_sessao_apaga_ao_desconectar`) |
| X01 | `src/RaceSpotter.Runtime/StatusText.cs:31` | `Connected && AwaitingSession` → `AwaitingSession` | ✅ Morto (`Aguardando_sessao_sem_conexao_mostra_aguardando_um_jogo`) |
| X02 | `src/RaceSpotter.Runtime/StatusText.cs:31` | `Connected && AwaitingSession` → `Connected` | ✅ Morto (2 testes) |
| X03 | `src/RaceSpotter.Runtime/StatusText.cs:31` | `AwaitingSession` → `!AwaitingSession` | ✅ Morto (3 testes) |
| X04 | `src/RaceSpotter.Runtime/StatusText.cs:26` | silenciado perde a prioridade quando aguarda sessão | ✅ Morto (`Incompativel_e_silenciado_tem_prioridade_sobre_aguardando_sessao`) |
| L01 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:192` | `ActiveVehicles == 0` → `true` | ✅ Morto (4 testes) |
| L02 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:192` | `ActiveVehicles == 0` → `false` | ✅ Morto (3 testes) |
| L03 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:228` | `IsAwaitingSession = false` → `true` no `Disconnect` | ✅ Morto (`CA_20_memoria_zerada_do_menu_fica_aguardando_sessao`) |
| L04 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90` | `&&` → `\|\|` em `UsesGameEvents` | ❌ Sobreviveu (52/52, repetido 3×) → R-01 |
| L05 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90` | só `_holdEvent is not null` | ❌ Sobreviveu (52/52) → R-01 |
| L05b | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90` | só `_dataEvent is not null` | ❌ Sobreviveu (52/52) → R-01 |
| L06 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:117` | `_nextEventProbe` não é definido no `TryConnect` | ✅ Morto (`Eventos_ausentes_sao_procurados_no_maximo_uma_vez_por_intervalo`) |
| L07 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:70` | `TotalSeconds` → `TotalMilliseconds` no intervalo | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |
| L08 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:291` | o evento da trava deixa de ser aberto | ✅ Morto (`Evento_da_trava_que_aparece_depois_e_sinalizado_ao_liberar`) |
| L09 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:292` | `_holdEvent` abre o nome do `DataEvent` | ✅ Morto (`CA_20_eventos_...`) |
| L10 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:148` | procura só se `_holdEvent is null` | ❌ Sobreviveu (52/52) → R-01 |

*A cor do ponto no Painel (`DashboardPage.cs:49-50`) não foi mutada, porque a camada App não tem projeto de teste. Ela fica para a validação manual.*

---

## Cobertura por UI (Telas)

### UI-01 — Menu do tray

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.aguardandoSessao`: primeira linha e tooltip | Sim | ✅ | `src/RaceSpotter.App/App.cs:159` e `:175`; texto em `src/RaceSpotter.Localization/UiText.cs:21` (pt-BR) e `:106` (en) |
| Item "Spotter ativo" com marcação (repasse) | Sim | ✅ | `src/RaceSpotter.App/App.cs:163`; repasse discriminado (P02r e P02r-true mortos) |

### UI-02 — Painel

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.aguardandoSessao`: linha de status sem "0 Hz" | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:51` e `src/RaceSpotter.Runtime/StatusText.cs:31-35` |
| `.aguardandoSessao`: ponto cinza | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:49-50` |

---

## Verificação da Decisão Arquitetural

### ADR-002 — Pipeline em tempo real com threads dedicadas e zero alocação

- **Implementação:** a parte nova do `Read` só grava um `bool` (`LmuTelemetrySource.cs:192`). A exceção da procura (~96 B, no máximo uma vez por intervalo e só sem os eventos) está registrada no código (`:145-146`) e em `docs/telemetry/lmu.md`. `ServiceStatus.Of` roda na thread da UI, fora do caminho crítico.
- **Evidência:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:410` (`Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);`)
- **Conformidade:** ✅

### ADR-003 — Um adaptador de telemetria por jogo, lendo memória compartilhada

- **Implementação:** o contrato ganhou `IsAwaitingSession`, e o adaptador do LMU deriva o estado da memória. O pump trata o contrato de forma genérica. O ADR registra que, sem frame, o estado vem da fonte.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:42`; `docs/architecture/proposta-arquitetural.md:167`
- **Conformidade:** ✅

---

## Notas ao processo (não-findings)

- **CLAUDE.md ausente:** os padrões observados continuam sem declaração. Vale gerar um `CLAUDE.md` na raiz, incluindo o padrão que os rounds 4 e 5 mostraram: um booleano repassado ou uma condição composta precisa de testes com os dois valores, ou com cada operando isolado.
- **Escopo do sensor entre rounds:** `UsesGameEvents` existe desde o round 1 (`f8d89e2`). O R-01 não foi criado agora; ficou visível porque o sensor ampliou as mutações de regressão.
- **Plano:** ao registrar este round, o campo `Bloqueio` da T-14 deve passar a `R-01 (REVIEW-T-14-2026-12-02-round5)`. A validação manual no LMU real continua prevista em `PLAN-001:916`.

---

## Round anterior

Comparação com `REVIEW-T-14-2026-12-02-round4.md` (round 4, ⛔ Bloqueado). Os `R-XX` da coluna abaixo são do round anterior.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round 4): o repasse de `spotterEnabled` em `ServiceStatus.Of` não era discriminado (P02r sobreviveu) | ✅ Resolvido | `StatusTextTests.cs:92` passa `spotterEnabled: true` e `:101` confere `Assert.True(status.SpotterEnabled)`. O teste de layout mantém `false` (`:76`, `:82`). P02r, P02r-true e S01 morreram. |

---

## Conclusão

O round 5 fechou o R-01 do round 4, e o RN-22 está coberto de ponta a ponta até a camada Runtime. Das 30 mutações, 26 morreram. As 4 sobreviventes têm uma única causa: os testes do adaptador do LMU sempre criam os eventos `Hold` e `Data` juntos.

**Próximos passos sugeridos:**
- Endereçar o R-01 com um teste de criação parcial dos eventos e rodar o round 6 com L04, L05, L05b e L10 reaplicados.
- Depois do merge, validar no LMU real a passagem do menu para a pista (`PLAN-001:916`).
