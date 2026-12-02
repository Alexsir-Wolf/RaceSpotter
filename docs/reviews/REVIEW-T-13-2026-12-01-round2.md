# Review: T-13 — Fatia de validação de layout ao conectar (round 2)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-003)
> **SPEC-UI:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md` (UI-01, UI-02)
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-01
> **Round:** 2
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O round 2 resolveu os bloqueios do round 1:
- O loop de telemetria foi extraído para o `TelemetryPump`, que é testável.
- A regra dos "frames seguidos" ganhou teste.
- A RN-23, o CA-21, o ADR-003 e a SPEC-UI foram atualizados.

O build não gera avisos, e 10 de 14 mutantes morreram.

Os novos bloqueios são três:
- **Suíte instável:** o `StatusTextTests` disputa com outro teste o estado global `UiText.Language`.
- **Mutantes sobreviventes:** quatro sobreviveram nas fronteiras das invariantes e na limpeza de `IsLayoutIncompatible`.
- **Estado de UI inalcançável:** o `UI-01.conectando`, declarado pela tarefa, nunca acontece.

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 4 |
| Importante | 1 |
| Sugestão   | 2 |
| **Total**  | **7** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras (RN) | RN-23 | Tamanho por igualdade e invariantes do SDK por 10 frames seguidos | ⚠️ Fronteiras sem teste (R-02) |
| Cenários (CA) | CA-21 | Adaptador, loop e texto cobertos | ⚠️ R-01, R-02, R-03 |
| Decisões base (ADR) | ADR-003 | Respeitada, com as consequências atualizadas | ✅ |
| Critérios de aceite | 2 | Os 2 atendidos | ⚠️ Suíte não está verde (R-01) |
| Telas e estados (UI) | UI-01 (conectando, layoutIncompativel), UI-02 (layoutIncompativel) | `layoutIncompativel` nas duas telas; `conectando` inalcançável | ❌ R-04 |
| Testes prometidos | 2 grupos | Os 2 existem | ✅ |

---

## Contexto da implementação

### Stack detectada

- .NET 10 NativeAOT (C#), Avalonia 12 com interface em código, xUnit v3 sobre Microsoft.Testing.Platform e BenchmarkDotNet.
- **Fonte:** proposta arquitetural, seção 6.2, e os `.csproj`.

### Padrões específicos aplicados

- **Caminho crítico sem alocação (RN-34, ADR-002): respeitado.**
  - `TelemetryPump.Step` só invoca delegates criados uma vez.
  - `IsPlausible` é estático e só lê ponteiro (`LmuTelemetrySource.cs:216-224`).
  - O LINQ de `SpotterService.TelemetryLoop` (`:241-245`) roda uma vez, na partida.
- **Só leitura (ADR-003): respeitado** (`LmuTelemetrySource.cs:77,82`).
- **Nomes `CA_XX_*` e paridade de `UiText`: respeitados.**

### Escopo do diff

- **Arquivos:** 18
- **Linhas:** +1089 / -144
- **Commits:** 3 (`b84811b`, `cb6a141`, `0c2876b`)
- **`check_commit.py`:** 0 erros nos três.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — `StatusTextTests` depende de estado global e deixa a suíte vermelha

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** CA-21, UI-02.layoutIncompativel
- **Evidência:** `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:33-35` (e `:24-26`); teste concorrente em `tests/RaceSpotter.Runtime.Tests/RuntimeTests.cs:139-142`, que troca `UiText.Language`.
- **Descrição:** o valor esperado e o real são montados em momentos diferentes. Enquanto isso, outra classe troca o idioma em paralelo. A suíte do Runtime falhou em 13 de 15 execuções (`Expected: "Conectado ao …" / Actual: "Connected to …"`). Com `-parallel none`, passou.
- **Por que é Bloqueante:** suíte vermelha.
- **Sugestão de correção:** colocar os testes que mexem em `UiText.Language` numa `[Collection]` sem paralelização e fixar o idioma no teste.

#### R-02 — As invariantes do `IsPlausible` não têm teste de fronteira (S1, S2 e S3 sobreviveram)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-23, CA-21
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:221-223`; testes em `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:55`, `:89` e `:95-96`.
- **Descrição:** os testes só usam valores muito fora da faixa. Três mutações passam sem que nenhum teste falhe:
  - `GamePhase <= 9` → `< 9`: a fase 9 (pausado) passaria a desligar o spotter.
  - `PlayerVehicleIdx <` → `<=`.
  - Sem o cast `(uint)`, um `NumVehicles` negativo seria aceito.
- **Por que é Bloqueante:** mutante sobrevivente em código novo.
- **Sugestão de correção:** testes de fronteira:
  - fase 9 por mais de 10 leituras não vira incompatível;
  - fase 10 vira;
  - `idx == active` vira;
  - `NumVehicles = -1` vira.

#### R-03 — Falta teste para a limpeza de `IsLayoutIncompatible` quando o jogo fecha (S4 sobreviveu)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-23, CA-21
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:112`; `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:168-174` usa uma fonte nova.
- **Descrição:** dá para remover o `IsLayoutIncompatible = false` do `catch` sem que nenhum teste falhe. Nesse caso, o aviso continua com o jogo fechado.
- **Por que é Bloqueante:** mutante sobrevivente.
- **Sugestão de correção:** marcar a fonte como incompatível, descartar os mapas e afirmar que o `TryConnect` seguinte deixa a flag `false`.

#### R-04 — O estado `UI-01.conectando`, declarado pela tarefa, é inalcançável

- **Eixo:** 6. Conformidade de interface
- **Referência cruzada:** UI-01.conectando, RN-22
- **Evidência:** `src/RaceSpotter.Runtime/StatusText.cs:37-38` exige `Game != None` e `!Connected`, mas `src/RaceSpotter.Runtime/TelemetryPump.cs:68` deriva `Connected` do próprio `Game`.
- **Descrição:** nenhum caminho de código produz o estado "conectando". O `UI-02.conectando` já era inalcançável na `main`.
- **Por que é Bloqueante:** estado declarado em `Telas:` que não existe em produção.
- **Sugestão de correção:** tirar o `conectando` do `Telas:` da T-13 e marcar o estado como não implementado na SPEC-UI, nas duas telas.

### 🟡 Importantes

#### R-05 — A validação no jogo continua pendente, e a igualdade estrita de tamanho aumenta o risco

- **Eixo:** 3. Aderência ao spec / 5. Qualidade
- **Referência cruzada:** RN-23, RN-22
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:83` e `:148`; `docs/telemetry/lmu.md` diz "Pendente".
- **Descrição:**
  - Ninguém confirmou que o LMU 1.4.2 cria o `LMU_Data` com exatamente `sizeof(SharedMemoryLayout)`.
  - O contador conta leituras, não frames: com o polling de 10 ms, 10 leituras são cerca de 100 ms.
- **Sugestão de correção:** rodar o roteiro no LMU antes da release e registrar a capacidade observada.

### 🟢 Sugestões

#### R-06 — O aviso fica preso se o jogo for desabilitado enquanto está incompatível

- **Evidência:** `src/RaceSpotter.Runtime/TelemetryPump.cs:172-175`
- **Sugestão:** limpar o aviso quando o jogo é desabilitado.

#### R-07 — `lmu.md` diz que o app só tenta de novo 30 s depois, mas a recusa por tamanho tenta a cada 1 s

- **Evidência:** `src/RaceSpotter.Runtime/TelemetryPump.cs:90` e `:182-185`
- **Sugestão:** ajustar o texto ou aplicar a espera de 30 s também à recusa no `TryConnect`.

---

## Cobertura por RN (Implementa)

### RN-23

- **Como foi implementada:**
  - **Tamanho por igualdade:** `LmuTelemetrySource.cs:82-88`.
  - **Invariantes:** `:216-224`, por frames seguidos (`:144-157`).
  - **Aviso:** `TelemetryPump.cs:113-118` e `:182-190`, até `StatusText.cs:21-24`, `DashboardPage.cs:48-51` e `App.cs:159`.
- **Asserções:**
  - `Assert.True(source.IsLayoutIncompatible)` (`LmuConnectionTests.cs:47`, `:75`)
  - `Assert.Equal(ReadResult.LayoutMismatch, …)` (`:64`, `:107`)
  - `Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame)` (`TelemetryPumpTests.cs:40`, `:52`)
- **Status:** ⚠️ Implementada, com as fronteiras sem teste (R-02, R-03).

## Cobertura por CA (Valida)

### CA-21

- **Testes:**
  - `LmuConnectionTests.cs:40`, `:51`, `:69`, `:82`, `:111`
  - `TelemetryPumpTests.cs:32`, `:44`, `:63`, `:76`
  - `StatusTextTests.cs:20`
- **Asserções:** "não conecta" (`:45-47`, `:74-75`); `LayoutMismatch` no 10º frame (`:64`); espera de 30 s (`TelemetryPumpTests.cs:57`, `:59`); limpeza do aviso (`:72`, `:85`).
- **Status:** ⚠️ Parcial (R-01, R-02, R-03).

---

## Sensor de discriminação

- **Profundidade:** completa, com 14 mutações. Entre elas, as reaplicações de M4, M5 e M6 do round 1.
- **Isolamento:** worktree em `D:\rs-sensor-t13r2`, removida no final. O `git status` da árvore real ficou igual ao de antes.
- **Baseline:** rodou em série, por causa do R-01.
- **Resultado:** 10 de 14 mortos.

| # | Arquivo:linha | Mutação | Morto? |
|---|---|---|---|
| A (M4 r1) | `LmuTelemetrySource.cs:157` | Reset de `_implausibleFrames` removido | ✅ |
| B (M5 r1) | `TelemetryPump.cs:184` | `TryConnectAny` não marca o jogo incompatível | ✅ |
| C (M6 r1) | `TelemetryPump.cs:116` | `LayoutMismatch` não marca o jogo incompatível | ✅ |
| D | `TelemetryPump.cs:117` | Espera de 30 s → 1 s | ✅ |
| E | `TelemetryPump.cs:128` | `NewData` não limpa o aviso | ✅ |
| F | `TelemetryPump.cs:186` | Jogo fechado não limpa o aviso | ✅ |
| G | `LmuTelemetrySource.cs:83` | `!=` → `<` | ✅ |
| L | `LmuTelemetrySource.cs:148` | Off-by-one no limite | ✅ |
| N | `LmuTelemetrySource.cs:224` | Invariante de `InRealtime` removida | ✅ |
| O | `StatusText.cs:21` | Aviso perde a prioridade | ✅ |
| S1 | `LmuTelemetrySource.cs:223` | `GamePhase <= 9` → `< 9` | ❌ R-02 |
| S2 | `LmuTelemetrySource.cs:222` | `PlayerVehicleIdx <` → `<=` | ❌ R-02 |
| S3 | `LmuTelemetrySource.cs:221` | Cast `(uint)` removido | ❌ R-02 |
| S4 | `LmuTelemetrySource.cs:112` | O `catch` não zera `IsLayoutIncompatible` | ❌ R-03 |

---

## Cobertura por UI (Telas)

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `UI-01.conectando` | Sim | ❌ | Inalcançável (R-04) |
| `UI-01.layoutIncompativel` | Sim | ✅ | `App.cs:159`, `StatusText.cs:21-24` |
| `UI-02.layoutIncompativel` | Sim | ✅ | `DashboardPage.cs:48-51` |

---

## Verificação da Decisão Arquitetural

### ADR-003

- **Implementação:** a validação fica no adaptador; o contrato ganhou `IsLayoutIncompatible`; o acesso continua só leitura.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:32-36` (contrato), `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:77,82` (só leitura), `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:216-224` (validação no adaptador).
- **Conformidade:** ✅. As consequências descritas no ADR batem com o código.

---

## Round anterior

Comparação com `REVIEW-T-13-2026-12-01.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (`SpotterService` sem teste) | ✅ Resolvido | O `TelemetryPump` tem testes; os mutantes B e C morreram |
| R-02 ("frames seguidos" sem teste) | ✅ Resolvido | `LmuConnectionTests.cs:111-134`; o mutante A morreu |
| R-03 (RN-23 parcial) | ✅ Resolvido | PRD, ADR-003 e plano atualizados; as fronteiras novas viraram o R-02 deste round |
| R-04 (validação no jogo) | ⚠️ Persiste | Ver R-05 deste round |
| R-05 (aviso depois de reconectar) | ✅ Resolvido (documentado) | Registrado em `lmu.md` |
| R-06 ("conectando" no tray) | ⚠️ Persiste de outra forma | Estado declarado, mas inalcançável (R-04 deste round) |

---

## Conclusão

A extração para o `TelemetryPump` resolveu o round 1. Falta uma suíte estável e cobrir as fronteiras das invariantes, porque são elas que decidem quando o spotter se desliga por engano.

**Próximos passos sugeridos:**
- Resolver R-01 a R-04 antes do merge.
- Validar no jogo (R-05) antes da release.
- R-06 e R-07 ficam a critério do autor.
