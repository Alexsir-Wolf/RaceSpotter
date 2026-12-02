# Review: T-14 — Fatia de status "aguardando sessão" e reabertura dos eventos do LMU (round 2)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md`
> **SPEC-UI de referência:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md`
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-02
> **Round:** 2
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O commit `3e21b7d` resolve os quatro itens do round 1:
- o "sem reconectar" agora é verificado, e o mutante de reconexão (M11) morre;
- o repasse de `AwaitingSession` passou para `ServiceStatus.Of`, que tem teste, e o mutante M05 morre;
- a alocação da procura dos eventos está registrada como exceção ao ADR-002, e há um teste de 0 B para a espera com eventos;
- o teste da procura usa um relógio injetado, sem `Thread.Sleep`.

O build não gera avisos e a suíte passa (154/154). Os testes do Telemetry rodaram 5 vezes e os do Runtime 3 vezes, sem nenhuma falha intermitente.

Um ponto ainda bloqueia (R-01). `ServiceStatus.Of` é uma função nova no diff e recebeu testes próprios, mas dois dos repasses dela não têm asserção: `FramesPerSecond` e `PausedUntil`. Os dois mutantes sobreviveram. O de `FramesPerSecond` deixa o Painel em "Conectado · 0 Hz" durante a sessão, e é justamente o "conectado com a frequência dos dados" da RN-22. Resta também uma Sugestão: uma referência de documentação ficou desatualizada (R-02).

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 1 |
| Importante | 0 |
| Sugestão   | 1 |
| **Total**  | **2** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras implementadas (RN) | RN-22, RN-31 | RN-22, RN-31 | ⚠️ RN-22: o repasse da frequência em `ServiceStatus.Of` não tem asserção (R-01) |
| Cenários validados (CA) | CA-20 | CA-20 coberto no adaptador, no pump, no serviço e no texto | ✅ |
| Decisões base (ADR) | ADR-002, ADR-003 | As duas respeitadas; a exceção do ADR-002 está registrada e testada | ✅ |
| Critérios de aceite da tarefa | 2 | 2 atendidos, com teste que discrimina | ✅ |
| Telas e estados (UI) | UI-01 (aguardandoSessao), UI-02 (aguardandoSessao) | os dois | ✅ |
| Testes prometidos | Unit (CA-20) + Manual | Unit entregue; o Manual é o ponto de validação humana do plano (`PLAN-001:916`) | ⚠️ manual pendente, como previsto |

---

## Contexto da implementação

### Stack detectada

- Desktop .NET 10 com NativeAOT (C#), com `TreatWarningsAsErrors` (`Directory.Build.props`)
- UI em Avalonia 12, montada em código, sem XAML
- Testes em xUnit v3 sobre Microsoft.Testing.Platform
- **Fonte:** proposta arquitetural (seção 6.2) e os `.csproj`

### Padrões específicos aplicados (lidos do projeto)

> ⚠️ O repositório **não tem `CLAUDE.md`** (lacuna). Os padrões abaixo foram observados no código e nos artefatos, mas não estão declarados. O piso de segurança foi aplicado, sem achados.

- Caminho crítico sem alocação (ADR-002). O padrão `*_nao_aloca_memoria` foi seguido no teste novo `LmuConnectionTests.cs:392`.
- Testes de cenário com o nome `CA_XX_*`.
- A coleção xUnit `UiText` roda sem paralelismo para os testes que mexem no idioma global (`StatusTextTests.cs:8`).
- Os testes do LMU usam memória sintética com nomes próprios por GUID (`LmuConnectionTests.cs:26-29`).

### Escopo do diff

- **Arquivos modificados:** 17 (6 de docs, incluindo o relatório do round 1; 7 de código; 4 de teste)
- **Linhas adicionadas/removidas:** +736 / -78 (o round 2 sozinho: +193 / -72 em 9 arquivos)
- **Commits:** 3 (`f8d89e2`, `f93b01c`, `3e21b7d`). O `check_commit` deu 0 erro e 0 aviso em todos.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — `ServiceStatus.Of` repassa `FramesPerSecond` e `PausedUntil` sem asserção (os mutantes N01 e N02 sobreviveram)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-22 ("conectado com a frequência dos dados"), UI-02.conectado, UI-01/UI-02.silenciado
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:46` (`pump.FramesPerSecond,`) e `src/RaceSpotter.Runtime/SpotterService.cs:50` (`pausedUntil,`); a asserção fraca fica em `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:59` (`Assert.StartsWith("Conectado ao LeMansUltimate", ...)`), e o teste de campos em `StatusTextTests.cs:70-78` passa `pausedUntil: null` e não confere a frequência.
- **Descrição:** o round 2 criou `ServiceStatus.Of` (`SpotterService.cs:34-54`) para tornar o status testável e o cobriu com três testes. O sensor trocou dois repasses e a suíte do Runtime continuou 49/49 nos dois casos:
  - **N01:** `pump.FramesPerSecond` por `0`. O Painel passaria a mostrar "Conectado ao Le Mans Ultimate · 0 Hz" em plena sessão.
  - **N02:** `pausedUntil` por `null`. O status perderia o "Silenciado até…" (UI-01/UI-02.silenciado).

  `Status_do_servico_leva_o_aviso_de_layout_do_loop` confere seis campos (`:72-78`), mas deixa de fora justamente `FramesPerSecond` e `PausedUntil`. O `CA_20_status_do_servico_leva_o_aguardando_sessao_do_loop_ate_o_texto`, depois de "entrou na pista", confere só o prefixo do texto (`:59`) e dá um único `Step` de 0,1 s, então a frequência nunca sai de 0.

  Esses repasses já existiam no `StatusOf` privado do `main`, também sem teste. Entraram no escopo porque a T-14 os reescreveu na função nova, e o teste dela se propõe a provar o repasse.
- **Por que é Bloqueante:** mutante sobrevivente em código novo do diff, e o N01 toca a parte da RN-22 que a tarefa declara implementar.
- **Sugestão de correção:** no teste `CA_20_*`, enfileirar `NewData` por mais de 1 s depois de entrar na pista e conferir o texto completo com a frequência, ou `Assert.Equal(N, status.FramesPerSecond)`; no teste de campos, passar um `pausedUntil` não nulo e fazer `Assert.Equal(until, status.PausedUntil)`.

### 🟡 Importantes

Nenhum.

### 🟢 Sugestões

#### R-02 — Referência de documentação desatualizada no construtor do LMU

- **Eixo:** 5. Qualidade do código
- **Referência cruzada:** RN-31
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:74` (`<inheritdoc cref="LmuTelemetrySource(LmuNames, TimeSpan)"/>`)
- **Descrição:** o construtor interno passou a ser `(LmuNames, TimeSpan, Func<long>?)` (`:67`), e a sobrecarga `(LmuNames, TimeSpan)` não existe mais. Como o projeto não gera arquivo de documentação, o compilador não acusa o problema, e o `inheritdoc` deixa de herdar a documentação.
- **Sugestão de correção:** atualizar o `cref` para `LmuTelemetrySource(LmuNames, TimeSpan, Func{long})`.

---

## Cobertura por RN (Implementa)

### RN-22 — O status mostrado na interface distingue estes estados: aguardando um jogo, jogo aberto aguardando a sessão, e conectado com a frequência dos dados.

- **Como foi implementada:** a cadeia tem cinco elos:
  - o adaptador marca `IsAwaitingSession = ActiveVehicles == 0` (`LmuTelemetrySource.cs:192`) e limpa o valor no `Disconnect` (`:228`);
  - o pump copia o estado a cada leitura (`TelemetryPump.cs:134`) e o zera ao desconectar (`:213`);
  - `ServiceStatus.Of` repassa o valor (`SpotterService.cs:54`), sem valor padrão no record (`:28-29`);
  - o `StatusText` dá prioridade a "aguardando sessão" sobre "conectado", sem a frequência (`StatusText.cs:31-35`);
  - o texto existe em pt-BR e en (`UiText.cs:21`, `:106`).
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:34-54`; `src/RaceSpotter.Runtime/StatusText.cs:31-35`
- **Asserção:** `Assert.True(status.AwaitingSession);` e `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:49-50`); `Assert.False(status.AwaitingSession);` depois de entrar na pista (`StatusTextTests.cs:58`); `Assert.True(source.IsAwaitingSession);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:301`); `Assert.True(_pump.AwaitingSession);` (`tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:143`)
- **Status:** ⚠️ O estado "aguardando sessão" está implementado e discriminado de ponta a ponta. A parte "conectado com a frequência dos dados" não tem asserção no repasse da função nova (R-01).

### RN-31 — O spotter roda a ≥ 60 Hz ou na frequência que o jogo publica. No iRacing, acompanha o evento do SDK.

- **Como foi implementada:** sem os eventos, `WaitForData` procura os eventos no máximo uma vez por intervalo e só com a fonte conectada (`LmuTelemetrySource.cs:142-149`). A abertura é incremental, com `??=` (`:289-294`), na mesma conexão. Com os eventos, a espera segue `hold` e `data` (`:157`), sem polling.
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:142-157`
- **Asserção:** `Assert.True(source.UsesGameEvents);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:335`); `Assert.True(source.IsAwaitingSession);` depois de abrir os eventos, que só passa sem reconexão (`LmuConnectionTests.cs:339`); `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`); com relógio injetado, `Assert.False(source.UsesGameEvents);` em `now = 2*ticks - 1` e `Assert.True(source.UsesGameEvents);` em `now = 2*ticks` (`LmuConnectionTests.cs:384`, `:388`)
- **Status:** ✅ Implementada e discriminada (M11r, N07, N08, N09 e N10 morreram).

---

## Cobertura por CA (Valida)

### CA-20 — Jogo aberto no menu

- **Teste:** `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:29` e `:38`; `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:136` e `:154`; `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:293` e `:318`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` sobre um status montado por `ServiceStatus.Of(pump, ...)` (`StatusTextTests.cs:45-50`); `Assert.True(source.IsAwaitingSession);` depois da abertura dos eventos, sem reconexão (`LmuConnectionTests.cs:339`); `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`); `Assert.Equal(ReadResult.NewData, source.Read(_frame));` na mesma conexão (`LmuConnectionTests.cs:349`)
- **Cobre o cenário Gherkin completo?** Sim, até a camada Runtime:
  - **Dado** (LMU no menu, memória zerada): ✅ `LmuConnectionTests.cs:328-329`.
  - **Então** (mostra "Jogo aberto, aguardando sessão", não "Conectado" a 0 Hz): ✅ do pump ao texto, passando pelo serviço (`StatusTextTests.cs:45-50`).
  - **E** (ao entrar na pista, segue os eventos sem polling): ✅ sem reconectar (`:339`) e sem polling (`:342`).
  - **Quando olho o Painel:** a camada App (Avalonia) não tem projeto de teste. Fica para a validação manual prevista em `PLAN-001:916`.
- **Status:** ✅

---

## Sensor de discriminação

- **Profundidade:** completa (13 mutações). Os dois sobreviventes do round 1 (M05 e M11) foram reaplicados, e 11 mutações novas cobriram o código que mudou neste round (`ServiceStatus.Of`, o relógio injetado e a condição da procura).
- **Isolamento:** worktree destacada em `D:\Projetos\rs-sensor-t14r2`, fora da árvore do repositório. Cada mutação foi aplicada só na worktree, conferida com `git diff`, compilada em Debug e desfeita antes da seguinte. O `git status --porcelain` do repositório ficou vazio antes e depois. A worktree foi removida e o `git worktree prune` rodou.
- **Linha de base:** verde, 154/154 (Runtime 49, Telemetry 52, Core 22, Audio 31), com 0 avisos de build. Cada mutante rodou o projeto de teste do código mutado, com timeout de 120 s.
- **Resultado:** 11/13 mortos.

| # | Arquivo:linha | Mutação aplicada | Morto? |
|---|---|---|---|
| M05r | `src/RaceSpotter.Runtime/SpotterService.cs:54` | `pump.AwaitingSession` → `false` (M05 do round 1) | ✅ Morto (`CA_20_status_do_servico_leva_o_aguardando_sessao_do_loop_ate_o_texto`) |
| M11r | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:148` | `OpenEvents();` → `Disconnect(); TryConnect();` (M11 do round 1) | ✅ Morto (`CA_20_eventos_do_jogo_que_aparecem_depois_sao_abertos_sem_reconectar`) |
| N01 | `src/RaceSpotter.Runtime/SpotterService.cs:46` | `pump.FramesPerSecond` → `0` | ❌ Sobreviveu → R-01 |
| N02 | `src/RaceSpotter.Runtime/SpotterService.cs:50` | `pausedUntil` → `null` | ❌ Sobreviveu → R-01 |
| N03 | `src/RaceSpotter.Runtime/SpotterService.cs:53` | `pump.IncompatibleGame` → `GameId.None` | ✅ Morto (`Status_do_servico_leva_o_aviso_de_layout_do_loop`) |
| N04 | `src/RaceSpotter.Runtime/SpotterService.cs:47` | `announcedLeft` → `announcedRight` | ✅ Morto (`Status_do_servico_leva_o_aviso_de_layout_do_loop`) |
| N05 | `src/RaceSpotter.Runtime/SpotterService.cs:42` | Ramo sem pump: `AwaitingSession` `false` → `true` | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| N06 | `src/RaceSpotter.Runtime/SpotterService.cs:44` | `pump.Game` → `GameId.None` | ✅ Morto (`CA_20_status_do_servico_...`) |
| N07 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:147` | Reagendamento sem o intervalo (`_clock()`) | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |
| N08 | `LmuTelemetrySource.cs:142` | `_clock() >= _nextEventProbe` → `>` (fronteira) | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |
| N09 | `LmuTelemetrySource.cs:117` | Primeira procura sem o intervalo, no `TryConnect` | ✅ Morto (`Eventos_ausentes_sao_procurados_no_maximo_uma_vez_por_intervalo`) |
| N10 | `LmuTelemetrySource.cs:71` | Relógio injetado ignorado (`Stopwatch.GetTimestamp` fixo) | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |
| N11 | `LmuTelemetrySource.cs:142` | `!UsesGameEvents &&` removido (procura continua com os eventos abertos) | ✅ Morto (`Espera_com_os_eventos_do_jogo_nao_aloca_memoria`) |

*A cor do ponto no Painel (`DashboardPage.cs:49-50`) não foi mutada, porque a camada App não tem projeto de teste. Ela fica para a validação manual.*

---

## Cobertura por UI (Telas)

### UI-01 — Menu do tray

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.aguardandoSessao` | Sim | ✅ | `src/RaceSpotter.App/App.cs:158-159`; texto em `src/RaceSpotter.Localization/UiText.cs:21` |

### UI-02 — Painel

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.aguardandoSessao`: linha de status sem "0 Hz" | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:51` e `src/RaceSpotter.Runtime/StatusText.cs:31-35` |
| `.aguardandoSessao`: ponto cinza | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:49-50` |
| `.aguardandoSessao`: cartão "Desempenho" mostra a frequência | Sim (a SPEC-UI foi esclarecida neste round) | ✅ | `docs/prototype/SPEC-UI-001-spotter-por-voz.md:127` |

---

## Verificação da Decisão Arquitetural

### ADR-002 — Pipeline em tempo real com threads dedicadas e zero alocação

- **Implementação:** a parte nova do `Read` só grava um `bool` (`LmuTelemetrySource.cs:192`). A exceção da procura (~96 B, no máximo uma vez por intervalo e só sem os eventos) está registrada no código (`:145-146`) e em `docs/telemetry/lmu.md:45`. Com os eventos abertos, a espera não aloca.
- **Evidência:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:410` (`Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);` em 200 esperas), que matou o N11.
- **Conformidade:** ✅

### ADR-003 — Um adaptador de telemetria por jogo, lendo memória compartilhada

- **Implementação:** o contrato ganhou `IsAwaitingSession`, o adaptador do LMU deriva o estado da memória, e o pump trata o contrato de forma genérica. O ADR passou a registrar que, sem frame, o estado vem da fonte.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:42`; `docs/architecture/proposta-arquitetural.md:167`
- **Conformidade:** ✅

---

## Notas ao processo (não-findings)

- **CLAUDE.md ausente:** os padrões observados (zero alocação, `CA_XX_*`, coleção `UiText`, memória sintética por GUID) continuam sem declaração. Vale gerar um `CLAUDE.md` na raiz.
- **Plano:** a T-14 segue `Bloqueado`. Ao registrar este round, o campo `Bloqueio` deve passar a apontar para `R-01 (REVIEW-T-14-2026-12-02-round2)`. A validação manual no LMU real continua prevista em `PLAN-001:916`.
- **Padrão emergente:** a `FakeTelemetrySource` virou um dublê compartilhado do Runtime (`tests/RaceSpotter.Runtime.Tests/FakeTelemetrySource.cs`).
- **Itens do round 1 que viraram documento:** a ambiguidade da SPEC-UI sobre "0 Hz" e a nota sobre o ADR-003 foram resolvidas no próprio diff (`SPEC-UI-001:127`, `proposta-arquitetural.md:167`).

---

## Round anterior

Comparação com `REVIEW-T-14-2026-12-02.md` (round 1, ⛔ Bloqueado). Os `R-XX` da coluna abaixo são do round anterior.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round 1): "sem reconectar" não verificado (M11 sobreviveu) | ✅ Resolvido | `LmuConnectionTests.cs:328-329` lê o menu antes, e `:339` confere `IsAwaitingSession` depois da abertura, sem nova leitura. Reaplicado como M11r, o mutante morreu. |
| R-02 (round 1): repasse de `AwaitingSession` sem teste (M05 sobreviveu) | ✅ Resolvido | O mapeamento foi para `ServiceStatus.Of` (`SpotterService.cs:34-54`), o valor padrão saiu do record (`:28-29`), e o teste `CA_20_status_do_servico_...` (`StatusTextTests.cs:38-60`) leva o estado do pump ao texto. Os outros repasses da mesma função ainda têm lacunas: ver R-01 deste round. |
| R-03 (round 1): alocação da procura sem registro contra o ADR-002 | ✅ Resolvido | Exceção registrada em `LmuTelemetrySource.cs:145-146` e em `docs/telemetry/lmu.md:45`; teste de 0 B com os eventos (`LmuConnectionTests.cs:392-411`), que matou o N11. |
| R-04 (round 1): teste da procura dependia do relógio real | ✅ Resolvido | Relógio injetado (`LmuTelemetrySource.cs:67-72`), e o teste avança o tempo de forma determinística (`LmuConnectionTests.cs:369-388`). |

---

## Conclusão

O round 2 fechou os quatro itens anteriores com asserções que discriminam. Falta um ajuste pequeno de teste: `ServiceStatus.Of` foi criada para tornar o status testável, mas o teste não confere a frequência nem o silêncio.

**Próximos passos sugeridos:**
- Endereçar R-01: conferir `FramesPerSecond` e `PausedUntil` nos testes de `ServiceStatus.Of`, e rodar o round 3.
- Considerar R-02: corrigir o `cref` do construtor do LMU.
- Depois do merge, validar no LMU real a passagem do menu para a pista (`PLAN-001:916`).
