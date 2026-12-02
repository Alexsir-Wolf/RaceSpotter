# Review: T-13 — Fatia de validação de layout ao conectar (round 7)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-003)
> **SPEC-UI:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md` (UI-01, UI-02)
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-01
> **Round:** 7
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O round 7 resolveu o bloqueio do round 6. Dois testes novos reconectam a mesma fonte do LMU depois da recusa, um pelas invariantes e outro pelo tamanho. Com eles, os mutantes L1 e L4 morreram.

Este round mudou só testes e o status do plano, sem tocar no código de produção. A suíte passa inteira em Debug, com 137 testes, e o build não gera avisos.

No sensor, as 8 mutações que mudam o comportamento morreram. Outras 2 eram equivalentes, ou seja, não mudam nada observável. Resta a validação no LMU real, que já vinha de rounds anteriores.

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 0 |
| Importante | 1 |
| Sugestão   | 0 |
| **Total**  | **1** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras (RN) | RN-23 | Tamanho, invariantes por frames seguidos, reset ao reconectar, aviso no loop e texto | ✅ (validação no jogo pendente: R-01) |
| Cenários (CA) | CA-21 | Adaptador, loop e texto | ✅ |
| Decisões base (ADR) | ADR-003 | Respeitada | ✅ |
| Critérios de aceite | 2 | 2 atendidos e testados | ✅ |
| Telas e estados (UI) | UI-01, UI-02 (layoutIncompativel) | Os dois | ✅ |
| Testes prometidos | 2 grupos | Os 2 existem | ✅ |

---

## Contexto da implementação

### Stack detectada

- .NET 10 NativeAOT (C#), Avalonia 12 com interface em código, xUnit v3 sobre Microsoft.Testing.Platform e BenchmarkDotNet.
- **Fonte:** proposta arquitetural, seção 6.2, e os `.csproj`.

### Padrões específicos aplicados

- **Caminho crítico sem alocação:** respeitado (`src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:128-177`).
- **Só leitura:** respeitado (`LmuTelemetrySource.cs:77`, `:82`).
- **Testes `CA_XX_*`:** respeitados (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:187`, `:219`).

### Escopo do diff

- **Arquivos:** 25
- **Linhas:** +2459 / -150
- **Commits:** 14; os deste round são o `ee713d7` e o `2c10869`
- **`check_commit.py`:** 0 erros nos 14.

---

## Findings detalhados

### 🔴 Bloqueantes

Nenhum.

### 🟡 Importantes

#### R-01 — A validação no LMU real continua pendente

- **Eixo:** 3. Aderência ao spec / 5. Qualidade do código
- **Referência cruzada:** RN-23, CA-21, ADR-003
- **Evidência:** `docs/telemetry/lmu.md:56`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:83`, `:220-224`
- **Descrição:** faltam confirmar no jogo:
  - a capacidade real do `LMU_Data`;
  - os valores de `playerHasVehicle` e `playerVehicleIdx` nas transições de sessão.

  Os testes usam memória sintética. Se o jogo real publicar outra capacidade ou valores fora das guardas, o usuário vai ver "versão incompatível" com um jogo que é compatível.
- **Sugestão de correção:** rodar o roteiro no LMU antes da release e registrar os valores em `docs/telemetry/lmu.md`. Isso não impede o merge.

### 🟢 Sugestões

Nenhuma.

---

## Cobertura por RN (Implementa)

### RN-23

- **Como foi implementada:**
  - **Tamanho:** `LmuTelemetrySource.cs:82-88`.
  - **Invariantes:** `:216-225`, contadas em `:144-157`.
  - **Reset ao conectar:** `:104-105`, agora com teste.
  - **Aviso no loop:** `TelemetryPump.cs:117-124`, `:189-192`.
  - **Texto:** `StatusText.cs:20-23`.
- **Asserções:**
  - `Assert.True(source.IsLayoutIncompatible)` (`LmuConnectionTests.cs:47`, `:75`, `:224`)
  - `Assert.Equal(ReadResult.LayoutMismatch, …)` (`:64`, `:120`, `:200`, `:215`)
  - `NoNewData` nos frames 1 a 9 depois de reconectar (`:210-213`)
  - `Assert.False(source.IsLayoutIncompatible)` depois de reconectar (`:206`, `:231`)
- **Asserção:** `Assert.Equal(ReadResult.LayoutMismatch, source.Read(_frame))` só no 10º frame implausível seguido, inclusive depois de reconectar (`LmuConnectionTests.cs:210-215`); `Assert.False(source.IsLayoutIncompatible)` depois de reconectar com a memória normal (`:206`, `:231`).
- **Status:** ✅ Implementada e discriminada; a validação no jogo é o R-01.

## Cobertura por CA (Valida)

### CA-21

- **Testes e asserções:**
  - **Tamanho:** `LmuConnectionTests.cs:45-47`, `:74-75`.
  - **Invariantes:** `:59-64`, `:115-120`.
  - **Frames isolados não viram incompatível:** `:248`, `:254`, `:257`.
  - **Reconexão:** `:205-206`, `:212`, `:215`, `:230-231`.
  - **Não lê e avisa:** `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:61-62`, `:70`, `:75-76`, `:87-88`, `:93`.
  - **Texto:** `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:31-33`.
- **Asserção:** `Assert.False(source.TryConnect()); Assert.True(source.IsLayoutIncompatible);` com tamanho diferente (`LmuConnectionTests.cs:45-47`); `Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame)` enquanto o app não lê (`TelemetryPumpTests.cs:75-76`); texto `"LeMansUltimate: versão do jogo incompatível. Verifique se há atualização do RaceSpotter."` (`StatusTextTests.cs:31-33`).
- **Cobre o Gherkin completo?** Sim.
- **Status:** ✅

---

## Sensor de discriminação

- **Profundidade:** completa, com 10 mutações no adaptador: L1 e L4 reaplicadas, 6 novas e 2 equivalentes.
- **Isolamento:** worktree em `D:\rs-sensor-t13r7`, removida ao final. O `git status` da árvore real ficou vazio antes e depois.
- **Baseline:** 137 testes verdes em Debug, rodados com `dotnet exec`.
- **Resultado:** os 8 mutantes que mudam o comportamento morreram.

| # | Arquivo:linha | Mutação | Morto? |
|---|---|---|---|
| L1 | `LmuTelemetrySource.cs:105` | O flag não é apagado na conexão | ✅ 2 testes |
| L4 | `LmuTelemetrySource.cs:104` | A contagem não zera na conexão | ✅ |
| M1 | `LmuTelemetrySource.cs:104` | Reset com off-by-one | ✅ 9 testes |
| M2 | `LmuTelemetrySource.cs:85` | Sem `Disconnect()` na recusa por tamanho | ✅ 2 testes |
| M3 | `LmuTelemetrySource.cs:86` | A recusa por tamanho não marca o flag | ✅ 4 testes |
| M4 | `LmuTelemetrySource.cs:83` | `!=` → `<` | ✅ |
| M5 | `LmuTelemetrySource.cs:148` | `<` → `<=` | ✅ 8 testes |
| M6 | `LmuTelemetrySource.cs:157` | Um frame plausível não zera a contagem | ✅ |
| E1 | `LmuTelemetrySource.cs:104`, `:192` | Reset movido para o `Disconnect` | ➖ Equivalente: toda reconexão passa antes pelo `Disconnect` |
| E2 | `LmuTelemetrySource.cs:85-86` | Ordem invertida entre `Disconnect` e o flag | ➖ Equivalente: o `Disconnect` não toca no flag |

---

## Cobertura por UI (Telas)

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `UI-01.layoutIncompativel` | Sim | ✅ | `src/RaceSpotter.App/App.cs:159`; `src/RaceSpotter.Runtime/StatusText.cs:20-23` |
| `UI-02.layoutIncompativel` | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:48-51`; `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:31-33` |

---

## Verificação da Decisão Arquitetural

### ADR-003

- **Implementação:**
  - o contrato ganhou `IsLayoutIncompatible`;
  - a validação fica no adaptador, só com leitura;
  - o loop só consome o resultado.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:32-36`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:77`, `:82-88`, `:216-225`; `src/RaceSpotter.Runtime/TelemetryPump.cs:117-124`, `:189-192`
- **Conformidade:** ✅

---

## Notas ao processo

- **Status antecipado:** o status da tarefa foi mudado para `Concluído` antes desta review. Nas próximas tarefas, vale mudar o status só depois do veredito.
- **Convenções sem `CLAUDE.md`:** o projeto tem convenções estáveis que ainda não estão documentadas: caminho crítico sem alocação, coleção `UiText` e nomes próprios de memória sintética. Vale registrá-las num `CLAUDE.md`.

---

## Round anterior

Comparação com `REVIEW-T-13-2026-12-01-round6.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (reconexão sem teste, L1 e L4) | ✅ Resolvido | `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:187-216` e `:219-232`; L1 e L4 morreram |
| R-02 (validação no jogo) | ⚠️ Persiste | Ver R-01 deste round |

---

## Conclusão

Os testes de reconexão fecharam a última lacuna. O adaptador e o loop estão bem discriminados, e a RN-23, o CA-21 e os dois estados de UI estão cobertos com evidência. A única ressalva é rodar o roteiro no LMU real.

**Próximos passos sugeridos:**
- Integrar a branch `task/PLAN-001-T-13` na base.
- Validar no LMU real antes da release (R-01).
