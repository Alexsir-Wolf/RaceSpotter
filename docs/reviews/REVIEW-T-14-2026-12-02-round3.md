# Review: T-14 — Fatia de status "aguardando sessão" e reabertura dos eventos do LMU (round 3)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md`
> **SPEC-UI de referência:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md`
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-02
> **Round:** 3
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O commit `53396c3` resolve os dois itens do round 2:
- o teste `CA_20_*` do serviço agora confere a frequência (`Assert.Equal(3, status.FramesPerSecond)`) e o texto completo com "· 3 Hz";
- o teste de campos passa um `pausedUntil` não nulo e confere o valor;
- o `cref` do construtor do LMU foi corrigido.

Reaplicados, os sobreviventes do round 2 (N01 e N02) morreram. O build tem 0 aviso, a suíte passa (154/154), e as execuções repetidas não mostraram falha intermitente (Runtime 5×, Telemetry 3×).

Um ponto ainda bloqueia (R-01). O sensor deste round mutou pela primeira vez o ramo "serviço parado" de `ServiceStatus.Of` (`SpotterService.cs:42`). Esse ramo é código novo do diff: no `main`, os dois caminhos usavam o mesmo `StatusOf`, e a T-14 duplicou os repasses. Cinco mutantes sobreviveram nesse ramo, porque o teste `Status_do_servico_parado_aguarda_um_jogo` só confere `Connected`, `AwaitingSession`, `IncompatibleGame` e o texto. O impacto prático é pequeno, porque o pump só é nulo na janela de partida, no modo `StartupProbe` e depois do `Stop`. Mesmo assim, é sobrevivente em código novo.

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
| Regras implementadas (RN) | RN-22, RN-31 | RN-22, RN-31 | ⚠️ RN-22: o ramo "parado" de `ServiceStatus.Of` repassa campos sem asserção (R-01) |
| Cenários validados (CA) | CA-20 | CA-20 coberto no adaptador, no pump, no serviço e no texto | ✅ |
| Decisões base (ADR) | ADR-002, ADR-003 | As duas respeitadas | ✅ |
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

- Caminho crítico sem alocação (ADR-002), com o padrão `*_nao_aloca_memoria` (`LmuConnectionTests.cs:392`).
- Testes de cenário com o nome `CA_XX_*`.
- A coleção xUnit `UiText` roda sem paralelismo para os testes que mexem no idioma global (`StatusTextTests.cs:8`).
- Os testes do LMU usam memória sintética com nomes por GUID.

### Escopo do diff

- **Arquivos modificados:** 18 (7 de docs, incluindo os relatórios dos rounds 1 e 2; 7 de código; 4 de teste)
- **Linhas adicionadas/removidas:** +980 / -78. O round 3 sozinho (`53396c3`) tem +11 / -4 em 2 arquivos.
- **Commits:** 5 (`f8d89e2`, `f93b01c`, `3e21b7d`, `864c0c6`, `53396c3`). O `check_commit` deu 0 erro e 0 aviso em todos.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — O ramo "serviço parado" de `ServiceStatus.Of` repassa campos sem asserção (5 mutantes sobreviveram)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-22, UI-01/UI-02 (silenciado, Spotter ativo, Voz ativa, erro de áudio)
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:42` (`? new(GameId.None, false, 0, announcedLeft, announcedRight, spotterEnabled, pausedUntil, voicePackName, audioError, GameId.None, false)`); a asserção fraca fica em `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:91-96`.
- **Descrição:** no `main`, os dois caminhos de `Status` passavam pelo mesmo `StatusOf`, e os campos que não vêm do pump eram repassados num só lugar. A T-14 trocou isso por um ternário com dois construtores, e os repasses ficaram duplicados no ramo `pump is null`. O teste desse ramo usa só valores padrão e confere `Connected`, `AwaitingSession`, `IncompatibleGame` e o texto. Com cada uma das mutações abaixo, a suíte do Runtime continuou 49/49:
  - **P01:** `pausedUntil` → `null`. O tray perderia o "Voltar a falar" com o serviço parado.
  - **P02:** `spotterEnabled` → `false`.
  - **P03:** `voicePackName` → `null`.
  - **P04:** `audioError` → `null`. Isso esconderia a faixa de erro de áudio.
  - **P05:** `announcedLeft` ↔ `announcedRight`.

  O alcance prático é pequeno: o pump só é nulo no modo `StartupProbe` (`src/RaceSpotter.App/App.cs:48-51`), entre o `Start` e a atribuição do `_pump`, e depois que o loop termina (`SpotterService.cs:279`).
- **Por que é Bloqueante:** mutante sobrevivente em código novo do diff.
- **Sugestão de correção:** eliminar a duplicação: montar um único `new(...)`, com `pump?.Game ?? GameId.None`, `pump?.Connected ?? false`, `pump?.FramesPerSecond ?? 0`, `pump?.IncompatibleGame ?? GameId.None` e `pump?.AwaitingSession ?? false`. Assim os repasses vivem num lugar só e as asserções que já existem (`StatusTextTests.cs:76-85`) passam a cobrir os dois caminhos. Como complemento, o teste do ramo parado deve passar valores fora do padrão e conferir cada um.

### 🟡 Importantes

Nenhum.

### 🟢 Sugestões

Nenhuma.

---

## Cobertura por RN (Implementa)

### RN-22 — O status mostrado na interface distingue estes estados: aguardando um jogo, jogo aberto aguardando a sessão, e conectado com a frequência dos dados.

- **Como foi implementada:**
  - o adaptador marca `IsAwaitingSession = ActiveVehicles == 0` (`LmuTelemetrySource.cs:192`) e limpa o valor no `Disconnect` (`:228`);
  - o pump copia o valor a cada leitura (`TelemetryPump.cs:134`) e o zera ao desconectar (`:213`);
  - `ServiceStatus.Of` repassa o estado, a frequência e o silêncio (`SpotterService.cs:34-54`);
  - o `StatusText` dá prioridade a "aguardando sessão" sobre "conectado", sem a frequência (`StatusText.cs:31-35`);
  - o texto existe em pt-BR e em en (`UiText.cs:21`, `:106`).
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:34-54`; `src/RaceSpotter.Runtime/StatusText.cs:31-41`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:50`); `Assert.Equal(3, status.FramesPerSecond);` e `Assert.Equal("Conectado ao LeMansUltimate · 3 Hz", ...)` (`StatusTextTests.cs:63-64`); `Assert.Equal("Aguardando um jogo", ...)` (`StatusTextTests.cs:96`); `Assert.True(source.IsAwaitingSession);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:301`); `Assert.True(_pump.AwaitingSession);` (`tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:143`)
- **Status:** ⚠️ Os três estados estão implementados e discriminados no caminho com o pump, incluindo a frequência (N01r morto). O ramo "parado" de `ServiceStatus.Of` ainda repassa campos sem asserção (R-01).

### RN-31 — O spotter roda a ≥ 60 Hz ou na frequência que o jogo publica. No iRacing, acompanha o evento do SDK.

- **Como foi implementada:** sem os eventos, `WaitForData` procura os eventos no máximo uma vez por intervalo e só com a fonte conectada (`LmuTelemetrySource.cs:142-149`). A abertura é incremental, com `??=` (`:291-293`), na mesma conexão. Com os eventos, a espera segue `hold` e `data`, sem polling.
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:142-157`
- **Asserção:** `Assert.True(source.UsesGameEvents);` (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:335`); `Assert.True(source.IsAwaitingSession);`, que só passa sem reconectar (`LmuConnectionTests.cs:339`); `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`); `Assert.False(source.UsesGameEvents);` / `Assert.True(source.UsesGameEvents);` na fronteira do relógio injetado (`LmuConnectionTests.cs:384`, `:388`)
- **Status:** ✅ Implementada e discriminada (P12 e P13 mortos neste round).

---

## Cobertura por CA (Valida)

### CA-20 — Jogo aberto no menu

- **Teste:** `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:29` e `:38`; `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:136` e `:154`; `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:293` e `:318`
- **Asserção:** `Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));` sobre um status montado por `ServiceStatus.Of(pump, ...)` (`tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:50`); `Assert.Equal("Conectado ao LeMansUltimate · 3 Hz", ...)` depois de entrar na pista (`StatusTextTests.cs:64`); `Assert.True(source.IsAwaitingSession);` depois de abrir os eventos sem reconectar (`LmuConnectionTests.cs:339`); `Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));` (`LmuConnectionTests.cs:342`); `Assert.Equal(ReadResult.NewData, source.Read(_frame));` (`LmuConnectionTests.cs:349`)
- **Cobre o cenário Gherkin completo?** Sim, até a camada Runtime:
  - **Dado** (LMU no menu, memória zerada): ✅ `LmuConnectionTests.cs:328-329`.
  - **Então** (mostra "Jogo aberto, aguardando sessão", não "Conectado" a 0 Hz): ✅ `StatusTextTests.cs:50`; na pista, a frequência real chega ao texto (`:63-64`).
  - **E** (ao entrar na pista, segue os eventos sem polling): ✅ `LmuConnectionTests.cs:339`, `:342`.
  - **Quando olho o Painel:** a camada App (Avalonia) não tem projeto de teste. Fica para a validação manual prevista em `PLAN-001:916`.
- **Status:** ✅

---

## Sensor de discriminação

- **Profundidade:** completa (17 mutações). Os sobreviventes do round 2 (N01 e N02) foram reaplicados, assim como M05 e N05; 5 mutações cobriram o ramo "parado" de `ServiceStatus.Of`; 8 mutações de regressão cobriram o `StatusText`, o pump e o adaptador do LMU.
- **Isolamento:** worktree destacada em `D:\Projetos\rs-sensor-t14r3`, fora da árvore do repositório. Cada mutação foi aplicada só na worktree, conferida com `git diff`, compilada em Debug e desfeita antes da seguinte. O `git status --porcelain` de `D:\Projetos\RaceSpotter` ficou vazio antes e depois. A worktree foi removida e o `git worktree prune` rodou.
- **Linha de base:** verde, 154/154 (Runtime 49, Telemetry 52, Core 22, Audio 31), com 0 aviso de build. Cada mutante rodou o projeto de teste do código mutado, com timeout de 120 s.
- **Resultado:** 12/17 mortos.

| # | Arquivo:linha | Mutação aplicada | Morto? |
|---|---|---|---|
| N01r | `src/RaceSpotter.Runtime/SpotterService.cs:46` | `pump.FramesPerSecond` → `0` (N01 do round 2) | ✅ Morto (`CA_20_status_do_servico_leva_o_aguardando_sessao_do_loop_ate_o_texto`) |
| N02r | `src/RaceSpotter.Runtime/SpotterService.cs:50` | `pausedUntil` → `null` (N02 do round 2) | ✅ Morto (`Status_do_servico_leva_o_aviso_de_layout_do_loop`) |
| M05r | `src/RaceSpotter.Runtime/SpotterService.cs:54` | `pump.AwaitingSession` → `false` | ✅ Morto (`CA_20_status_do_servico_...`) |
| N05r | `src/RaceSpotter.Runtime/SpotterService.cs:42` | Ramo parado: `AwaitingSession` `false` → `true` | ✅ Morto (`Status_do_servico_parado_aguarda_um_jogo`) |
| P01 | `src/RaceSpotter.Runtime/SpotterService.cs:42` | Ramo parado: `pausedUntil` → `null` | ❌ Sobreviveu → R-01 |
| P02 | `src/RaceSpotter.Runtime/SpotterService.cs:42` | Ramo parado: `spotterEnabled` → `false` | ❌ Sobreviveu → R-01 |
| P03 | `src/RaceSpotter.Runtime/SpotterService.cs:42` | Ramo parado: `voicePackName` → `null` | ❌ Sobreviveu → R-01 |
| P04 | `src/RaceSpotter.Runtime/SpotterService.cs:42` | Ramo parado: `audioError` → `null` | ❌ Sobreviveu → R-01 |
| P05 | `src/RaceSpotter.Runtime/SpotterService.cs:42` | Ramo parado: `announcedLeft` ↔ `announcedRight` | ❌ Sobreviveu → R-01 |
| P06 | `src/RaceSpotter.Runtime/StatusText.cs:31` | `status.Connected &&` removido | ✅ Morto (`Aguardando_sessao_sem_conexao_mostra_aguardando_um_jogo`) |
| P07 | `src/RaceSpotter.Runtime/StatusText.cs:31` | `status.AwaitingSession` → `!status.AwaitingSession` | ✅ Morto (3 testes, incluindo `CA_20_jogo_no_menu_mostra_aguardando_sessao_sem_frequencia`) |
| P08 | `src/RaceSpotter.Runtime/TelemetryPump.cs:134` | `_source.IsAwaitingSession` → `false` | ✅ Morto (3 testes `CA_20_*`) |
| P09 | `src/RaceSpotter.Runtime/TelemetryPump.cs:213` | `_awaitingSession = false;` removido do `Disconnect` | ✅ Morto (`CA_20_aguardando_sessao_apaga_ao_desconectar`) |
| P10 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:192` | `ActiveVehicles == 0` → `< 0` | ✅ Morto (3 testes, incluindo `CA_20_memoria_zerada_do_menu_fica_aguardando_sessao`) |
| P11 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:228` | `IsAwaitingSession = false;` removido do `Disconnect` | ✅ Morto (`CA_20_memoria_zerada_do_menu_fica_aguardando_sessao`) |
| P12 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:148` | `OpenEvents();` removido da procura | ✅ Morto (3 testes, incluindo `CA_20_eventos_do_jogo_que_aparecem_depois_sao_abertos_sem_reconectar`) |
| P13 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:142` | `_clock() >= _nextEventProbe` → `>` | ✅ Morto (`Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa`) |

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
| `.aguardandoSessao`: linha de status sem "0 Hz" | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:52` e `src/RaceSpotter.Runtime/StatusText.cs:31-35` |
| `.aguardandoSessao`: ponto cinza | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:49-50` |
| `.aguardandoSessao`: cartão "Desempenho" mostra a frequência | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:58`; `docs/prototype/SPEC-UI-001-spotter-por-voz.md:127` |

---

## Verificação da Decisão Arquitetural

### ADR-002 — Pipeline em tempo real com threads dedicadas e zero alocação

- **Implementação:** a parte nova do `Read` só grava um `bool` (`LmuTelemetrySource.cs:192`). A exceção da procura (~96 B, no máximo uma vez por intervalo e só sem os eventos) está registrada no código (`:145-146`) e em `docs/telemetry/lmu.md:45`. O round 3 não tocou no caminho crítico.
- **Evidência:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:410` (`Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);`)
- **Conformidade:** ✅

### ADR-003 — Um adaptador de telemetria por jogo, lendo memória compartilhada

- **Implementação:** o contrato ganhou `IsAwaitingSession`, o adaptador do LMU deriva o estado da memória, e o pump trata o contrato de forma genérica. O ADR registra que, sem frame, o estado vem da fonte.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:42`; `docs/architecture/proposta-arquitetural.md:167`
- **Conformidade:** ✅

---

## Notas ao processo (não-findings)

- **CLAUDE.md ausente:** os padrões observados continuam sem declaração. Vale gerar um `CLAUDE.md` na raiz.
- **Plano:** ao registrar este round, o campo `Bloqueio` da T-14 deve passar a apontar para `R-01 (REVIEW-T-14-2026-12-02-round3)`. A validação manual no LMU real continua prevista em `PLAN-001:916`.
- **Escopo do sensor entre rounds:** o R-01 deste round não é regressão. O ramo "parado" já existia desde o round 2, mas o sensor do round 2 só mutou o `AwaitingSession` dele (N05).
- **Contrato `ITelemetrySource`:** a interface ganhou um membro, mas é um contrato interno da solução, sem consumidor externo. Não é uma porta de mão única não declarada.

---

## Round anterior

Comparação com `REVIEW-T-14-2026-12-02-round2.md` (round 2, ⛔ Bloqueado). Os `R-XX` da coluna abaixo são do round anterior.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round 2): `ServiceStatus.Of` repassa `FramesPerSecond` e `PausedUntil` sem asserção (N01 e N02 sobreviveram) | ✅ Resolvido | O teste `CA_20_*` dá três `NewData` em 1,2 s e confere `Assert.Equal(3, status.FramesPerSecond)` e o texto "· 3 Hz" (`StatusTextTests.cs:52-64`). O teste de campos passa `until` e confere `Assert.Equal(until, status.PausedUntil)` (`:75-85`). N01r e N02r morreram. O ramo "parado" ficou com repasses sem asserção: ver R-01 deste round. |
| R-02 (round 2): `cref` desatualizado no construtor do LMU | ✅ Resolvido | `LmuTelemetrySource.cs:74` agora aponta para `LmuTelemetrySource(LmuNames, TimeSpan, Func{long})`. |

---

## Conclusão

O round 3 fechou os dois itens do round 2 com asserções que discriminam, e as 8 mutações de regressão morreram. Falta fechar o ramo "serviço parado" de `ServiceStatus.Of`, que a própria T-14 criou ao duplicar os repasses.

**Próximos passos sugeridos:**
- Endereçar R-01: unificar `ServiceStatus.Of` num único construtor e reforçar o teste do ramo parado com valores fora do padrão. Depois, rodar o round 4.
- Depois do merge, validar no LMU real a passagem do menu para a pista (`PLAN-001:916`).
