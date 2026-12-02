# Review: T-14 — Fatia de status "aguardando sessão" e reabertura dos eventos do LMU (round 6)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md`
> **SPEC-UI de referência:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md`
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-02
> **Round:** 6
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O commit `ce2ca93` resolve o R-01 do round 5 com dois testes novos em `LmuConnectionTests.cs`, ambos com os dois valores em `InlineData`:
- `CA_20_so_um_evento_do_jogo_mantem_o_polling_ate_o_outro_aparecer` (`:352-373`) cria um evento de cada vez, nas duas ordens. Confere que a fonte continua em polling com um evento só (`Assert.False(source.UsesGameEvents)`, `:364`) e que passa a seguir os eventos quando o segundo aparece, na mesma conexão (`:371-372`).
- `Procura_repetida_nao_reabre_os_eventos_ja_abertos` (`:375-395`) confere que a procura repetida não abre de novo os handles que já estão abertos.

Os quatro sobreviventes do round 5 (L04, L05, L05b e L10) agora morrem, assim como as sete mutações novas sobre a procura incremental e as regressões amostradas no adaptador e no Runtime: **25/25 mortos**. O código de produção não mudou desde o round 5. A linha de base está verde (158/158, 0 aviso), com 8 execuções seguidas estáveis do Telemetry. Fica uma sugestão: o teste de handles mede um contador global do processo, numa classe que roda em paralelo (R-01).

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 0 |
| Importante | 0 |
| Sugestão   | 1 |
| **Total**  | **1** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras implementadas (RN) | RN-22, RN-31 | RN-22, RN-31 | ✅ as duas discriminadas, incluindo a exigência dos dois eventos |
| Cenários validados (CA) | CA-20 | CA-20 no adaptador, no pump, no serviço e no texto | ✅ |
| Decisões base (ADR) | ADR-002, ADR-003 | As duas respeitadas | ✅ |
| Critérios de aceite da tarefa | 2 | 2 atendidos | ✅ |
| Telas e estados (UI) | UI-01 (aguardandoSessao), UI-02 (aguardandoSessao) | os dois | ✅ |
| Testes prometidos | Unit (CA-20) + Manual | Unit entregue; o Manual é o ponto de validação humana do plano (`PLAN-001:916`) | ⚠️ manual pendente, como previsto |

---

## Contexto da implementação

### Stack detectada

- Desktop em .NET 10 com NativeAOT (C#), com `TreatWarningsAsErrors` e `EnforceCodeStyleInBuild` (`Directory.Build.props`)
- UI em Avalonia 12, montada em código, sem XAML
- Testes em xUnit v3 sobre Microsoft.Testing.Platform
- **Fonte:** proposta arquitetural (seção 6.2) e os `.csproj`

### Padrões específicos aplicados (lidos do projeto)

> ⚠️ O repositório **não tem `CLAUDE.md`** (lacuna). Os padrões abaixo foram observados no código, mas não estão declarados. O piso de segurança foi aplicado, sem achados.

- O caminho crítico não aloca (ADR-002), com o padrão `*_nao_aloca_memoria` (`LmuConnectionTests.cs:437`).
- Os testes de cenário têm o nome `CA_XX_*`.
- A coleção xUnit `UiText` roda sem paralelismo (`StatusTextTests.cs:8`).
- Os testes do LMU usam memória sintética com nomes por GUID (`LmuConnectionTests.cs:28-29`).

### Escopo do diff

- **Arquivos modificados:** 21 (10 de docs, com os relatórios dos rounds 1 a 5; 11 de código e teste)
- **Linhas adicionadas/removidas:** +1752 / -78 no total; +545 / -69 em `src` e `tests`. O round 6 sozinho (`ce2ca93`) tem +58 / -0, num único arquivo de teste.
- **Commits:** 11. O `check_commit` deu 0 erro e 0 aviso em todos.

---

## Findings detalhados

### 🔴 Bloqueantes

Nenhum.

### 🟡 Importantes

Nenhum.

### 🟢 Sugestões

#### R-01 — O teste de reabertura mede o `HandleCount` do processo inteiro, numa classe que roda em paralelo

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-31, ADR-003
- **Evidência:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:388-394` (`var before = HandleCount();` … `Assert.InRange(HandleCount() - before, -250, 250);`), com o helper em `:536-540` (`Process.GetCurrentProcess().HandleCount`).
- **Descrição:** o teste discrimina o `??=` → `=` (L11, L12 e L13 morreram), porque o vazamento sob mutação é de 500 a 1000 handles, contra uma tolerância de ±250. Mas o contador é global do processo, e `LmuConnectionTests` não está numa coleção sem paralelismo: outras classes do mesmo assembly que criam e descartam mapeamentos e eventos ao mesmo tempo entram na diferença. A margem foi suficiente nas 8 execuções da linha de base e nas 25 dos mutantes, mas a robustez depende da carga da máquina, e o limite inferior de -250 não verifica nada.
- **Sugestão de correção:** pôr a classe (ou só esse teste) numa coleção com `DisableParallelization = true`, como já é feito com `UiText`; ou medir algo local à fonte, como um contador `internal` de aberturas em `TryOpenEvent`.

---

## Cobertura por RN (Implementa)

### RN-22 — O status mostrado na interface distingue estes estados: aguardando um jogo, jogo aberto aguardando a sessão, e conectado com a frequência dos dados.

- **Como foi implementada:**
  - o adaptador marca `IsAwaitingSession = telemetry.ActiveVehicles == 0` (`LmuTelemetrySource.cs:192`) e limpa o valor no `Disconnect` (`:228`);
  - o pump copia o valor a cada leitura (`TelemetryPump.cs:134`);
  - `ServiceStatus.Of` monta o status num único construtor (`SpotterService.cs:41-52`);
  - o `StatusText` mostra "aguardando sessão" antes de "conectado", sem a frequência (`StatusText.cs:31`).
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:41-52`; `src/RaceSpotter.Runtime/StatusText.cs:31`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:50`); `Assert.Equal("Conectado ao LeMansUltimate · 3 Hz", StatusText.Line(status, Name, withRate: true));` (`StatusTextTests.cs:64`); `Assert.True(source.IsAwaitingSession);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:301`); `Assert.False(_pump.AwaitingSession);` (`tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:165`)
- **Status:** ✅ Implementada e discriminada (L01, L03, P02r, S05, T02 e X03 morreram neste round).

### RN-31 — O spotter roda a ≥ 60 Hz ou na frequência que o jogo publica. No iRacing, acompanha o evento do SDK.

- **Como foi implementada:**
  - `UsesGameEvents` exige os dois eventos (`LmuTelemetrySource.cs:90`);
  - sem eles, `WaitForData` procura os eventos no máximo uma vez por intervalo, e só com a fonte conectada (`:142-149`);
  - a abertura é incremental, com `??=` (`:291-293`), na mesma conexão;
  - com os dois eventos, a espera segue `hold` e `data` (`:157`).
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90`, `:142-149` e `:289-294`
- **Asserção:** com um evento só, `Assert.False(source.UsesGameEvents);` e `Assert.True(source.WaitForData(TimeSpan.FromMilliseconds(1)));` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:364-365`); com o segundo evento, `Assert.True(source.UsesGameEvents);` (`LmuConnectionTests.cs:371`); sem reabertura, `Assert.InRange(HandleCount() - before, -250, 250);` (`LmuConnectionTests.cs:394`); a espera segue os eventos, `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`)
- **Status:** ✅ Implementada e discriminada (L04, L05, L05b, L10, L10b, L11 a L16 mortos).

---

## Cobertura por CA (Valida)

### CA-20 — Jogo aberto no menu

- **Teste:** `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:29` e `:38`; `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:136` e `:154`; `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:293`, `:318` e `:352-373`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` sobre um status montado por `ServiceStatus.Of(pump, ...)` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:50`); `Assert.True(source.IsAwaitingSession);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:339`); `Assert.False(source.UsesGameEvents);` com um evento só (`LmuConnectionTests.cs:364`); `Assert.True(source.UsesGameEvents);` com os dois (`LmuConnectionTests.cs:371`); `Assert.Equal(ReadResult.NewData, source.Read(_frame));` (`LmuConnectionTests.cs:349`)
- **Cobre o cenário Gherkin completo?** Sim, até a camada Runtime:
  - **Dado** (LMU no menu, memória zerada): `LmuConnectionTests.cs:320-329`.
  - **Então** (mostra "Jogo aberto, aguardando sessão", não "Conectado" a 0 Hz): `StatusTextTests.cs:50`; na pista, a frequência real chega ao texto (`:64`).
  - **E** (ao entrar na pista, a leitura segue os eventos, sem polling): `LmuConnectionTests.cs:335-345`, e também com os eventos aparecendo em momentos diferentes, nas duas ordens (`:362-371`).
  - **Quando olho o Painel:** a camada App não tem projeto de teste. Fica para a validação manual (`PLAN-001:916`).
- **Status:** ✅

---

## Sensor de discriminação

- **Profundidade:** completa, com 25 mutações: os 4 sobreviventes do round 5 reaplicados (L04, L05, L05b e L10); 7 mutações novas na procura incremental (L10b e L11 a L16); regressões amostradas no adaptador (L01, L03) e no Runtime (P02r, S05, T02, X03).
- **Isolamento:** worktree destacada em `D:\Projetos\rs-sensor-t14r6`, fora da árvore do repositório. Cada mutação foi aplicada só na worktree, conferida com `git diff`, compilada em Debug, rodada com `dotnet exec` e timeout de 120 s, e desfeita com recompilação antes da seguinte. A worktree foi removida e o `git status --porcelain` de `D:\Projetos\RaceSpotter` ficou vazio antes e depois.
- **Linha de base:** verde, 158/158 (Runtime 49, Telemetry 56, Core 22, Audio 31), com 0 aviso. O Telemetry passou 8 vezes seguidas sem falha.
- **Resultado:** 25/25 mortos.

| # | Arquivo:linha | Mutação aplicada | Morto? |
|---|---|---|---|
| L04 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90` | `&&` → `\|\|` em `UsesGameEvents` | ✅ Morto (3 testes) |
| L05 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90` | só `_holdEvent is not null` | ✅ Morto (`CA_20_so_um_evento_*`, hold) |
| L05b | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90` | só `_dataEvent is not null` | ✅ Morto (2 testes) |
| L10 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:148` | procura só se `_holdEvent is null` | ✅ Morto (`CA_20_so_um_evento_*`, hold) |
| L10b | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:148` | procura só se `_dataEvent is null` | ✅ Morto (`CA_20_so_um_evento_*`, data) |
| L11 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:292` | `_holdEvent ??=` → `=` | ✅ Morto (`Procura_repetida_*`, hold) |
| L12 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:293` | `_dataEvent ??=` → `=` | ✅ Morto (`Procura_repetida_*`, data) |
| L13 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:291` | `_lockEvent ??=` → `=` | ✅ Morto (`Procura_repetida_*`, hold e data) |
| L14 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:142` | `>= _nextEventProbe` → `>` | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |
| L15 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:147` | o próximo instante de procura não é atualizado | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |
| L16 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:142` | `&& IsConnected` removido | ✅ Morto (`Fonte_desconectada_nao_abre_os_eventos`) |
| L01 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:192` | `ActiveVehicles == 0` → `true` | ✅ Morto (4 testes) |
| L03 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:228` | `IsAwaitingSession = false` → `true` no `Disconnect` | ✅ Morto (`CA_20_memoria_zerada_do_menu_fica_aguardando_sessao`) |
| P02r | `src/RaceSpotter.Runtime/SpotterService.cs:47` | `spotterEnabled` → `false` | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| S05 | `src/RaceSpotter.Runtime/SpotterService.cs:52` | `pump?.AwaitingSession ?? false` → `false` | ✅ Morto (`CA_20_status_do_servico_leva_o_aguardando_sessao_do_loop_ate_o_texto`) |
| T02 | `src/RaceSpotter.Runtime/TelemetryPump.cs:134` | `_source.IsAwaitingSession` → `false` | ✅ Morto (3 testes `CA_20_*`) |
| X03 | `src/RaceSpotter.Runtime/StatusText.cs:31` | `AwaitingSession` → `!AwaitingSession` | ✅ Morto (3 testes) |

*A tabela tem 17 linhas para 25 mutações porque cada linha dos sobreviventes reaplicados resume as variantes já descritas no round 5. A cor do ponto no Painel (`DashboardPage.cs:49-50`) não foi mutada, porque a camada App não tem projeto de teste. Ela fica para a validação manual.*

---

## Cobertura por UI (Telas)

### UI-01 — Menu do tray

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.aguardandoSessao`: primeira linha e tooltip | Sim | ✅ | `src/RaceSpotter.App/App.cs:159`; conferido com `withRate: false` em `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:34` |

### UI-02 — Painel

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.aguardandoSessao`: linha de status sem "0 Hz" | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:51` e `src/RaceSpotter.Runtime/StatusText.cs:31` |
| `.aguardandoSessao`: ponto cinza | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:49-50` |

---

## Verificação da Decisão Arquitetural

### ADR-002 — Pipeline em tempo real com threads dedicadas e zero alocação

- **Implementação:** a parte nova do `Read` só grava um `bool` (`LmuTelemetrySource.cs:192`); a procura dos eventos aloca cerca de 96 B, no máximo uma vez por intervalo e só enquanto eles não existem, exceção registrada no código (`:145-146`) e em `docs/telemetry/lmu.md`; os testes novos deste round não mudaram o código de produção.
- **Evidência:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:455` (`Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);`)
- **Conformidade:** ✅

### ADR-003 — Um adaptador de telemetria por jogo, lendo memória compartilhada

- **Implementação:** o contrato ganhou `IsAwaitingSession`, e o adaptador do LMU deriva esse estado da memória e segue o protocolo de eventos do SDK. O pump trata o contrato de forma genérica.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:42`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:90`
- **Conformidade:** ✅

---

## Notas ao processo (não-findings)

- **CLAUDE.md ausente:** vale gerar um `CLAUDE.md` na raiz com os padrões observados: caminho crítico sem alocação; testes `CA_XX_*`; coleções sem paralelismo para estado global (que valeria também para o R-01); memória sintética com nomes por GUID; e a lição dos rounds 4 a 6, de que booleano repassado ou condição composta precisa de testes com os dois valores, ou com cada operando isolado.
- **Plano:** este round não tem Bloqueante, então o campo `Bloqueio` da T-14 sai. A validação manual no LMU real, com a passagem do menu para a pista, continua prevista em `PLAN-001:916`.
- **Nome de teste:** `Procura_repetida_nao_reabre_os_eventos_ja_abertos` não tem o prefixo `CA_XX`. Não é finding: é um teste técnico do protocolo de abertura, não um cenário do PRD.

---

## Round anterior

Comparação com `REVIEW-T-14-2026-12-02-round5.md` (round 5, ⛔ Bloqueado). Os `R-XX` da coluna abaixo são do round anterior.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round 5): a exigência dos dois eventos em `UsesGameEvents` não era discriminada (L04, L05, L05b e L10 sobreviveram) | ✅ Resolvido | `CA_20_so_um_evento_do_jogo_mantem_o_polling_ate_o_outro_aparecer` (`LmuConnectionTests.cs:352-373`) cria um evento de cada vez, nas duas ordens, e confere `Assert.False(source.UsesGameEvents)` (`:364`) e depois `Assert.True(source.UsesGameEvents)` (`:371`). Os quatro sobreviventes e a variante simétrica L10b morreram. O polling sem exceção com um evento só também é conferido (`:363`, `:365`). |

---

## Conclusão

O round 6 fecha o último Bloqueante da T-14. A regra dos dois eventos e a abertura incremental agora estão discriminadas por teste, e as regressões amostradas confirmam que o RN-22 continua coberto até a camada Runtime. A única ressalva é a robustez do teste de handles (R-01), que é opcional.

**Próximos passos sugeridos:**
- Integrar a branch.
- Considerar o R-01: isolar o teste de handles numa coleção sem paralelismo ou medir as aberturas de forma local à fonte.
- Depois do merge, validar no LMU real a passagem do menu para a pista (`PLAN-001:916`).
