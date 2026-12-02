# Review: T-13 — Fatia de validação de layout ao conectar (round 6)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-003)
> **SPEC-UI:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md` (UI-01, UI-02)
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-01
> **Round:** 6
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O round 6 resolveu o bloqueio do round 5: o mutante P6 agora derruba 2 testes, e a limpeza redundante saiu. O `TelemetryPump` ficou bem discriminado, com as 12 mutações nele mortas. O build não gera avisos, e os 135 testes passam.

O bloqueio novo está no adaptador do LMU. Um `TryConnect` bem-sucedido zera a contagem de frames implausíveis e apaga o `IsLayoutIncompatible` (`LmuTelemetrySource.cs:104-105`). Nenhum teste reconecta a mesma fonte depois de um estado incompatível, e por isso os mutantes L1 e L4 sobrevivem. O L4 muda o comportamento: depois da espera de 30 s, um único frame implausível já vira "incompatível".

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 1 |
| Importante | 1 |
| Sugestão   | 0 |
| **Total**  | **2** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras (RN) | RN-23 | Tamanho, invariantes, aviso e reconexão do loop | ⚠️ "Vários frames seguidos" sem teste depois da reconexão (R-01) |
| Cenários (CA) | CA-21 | Adaptador, loop e texto | ⚠️ Parcial (R-01) |
| Decisões base (ADR) | ADR-003 | Respeitada | ✅ |
| Critérios de aceite | 2 | 2 atendidos no código | ⚠️ R-01 |
| Telas e estados (UI) | UI-01, UI-02 (layoutIncompativel) | Os dois | ✅ |
| Testes prometidos | 2 grupos | Os 2 existem | ✅ |

---

## Contexto da implementação

### Stack detectada

- .NET 10 NativeAOT (C#), Avalonia 12 com interface em código, xUnit v3 sobre Microsoft.Testing.Platform e BenchmarkDotNet.
- **Fonte:** proposta arquitetural, seção 6.2, e os `.csproj`.

### Padrões específicos aplicados

Todos respeitados:
- caminho crítico sem alocação (`TelemetryPump.cs:178-182`);
- só leitura (`LmuTelemetrySource.cs:77`, `:82`);
- nomes `CA_XX_*`;
- coleção `UiText`.

### Escopo do diff

- **Arquivos:** 24
- **Linhas:** +2223 / -150
- **Commits:** 12; os deste round são o `50d44e4` e o `acf2fc4`
- **`check_commit.py`:** 0 erros nos 12.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — Nenhum teste reconecta a fonte do LMU depois de um estado incompatível (L1 e L4 sobreviveram)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-23, CA-21, ADR-003
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:104-105` (resets na conexão); `:148-154` (contagem); `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:222-223` (só fonte nova) e `:172-184` (só reconexão que falha); `src/RaceSpotter.Runtime/TelemetryPump.cs:174-187` (o loop reusa a mesma instância).
- **Descrição:**
  - **L4:** sem `_implausibleFrames = 0;` no `TryConnect`, a contagem fica em 10 depois de um `LayoutMismatch`. Quando a mesma instância reconecta, 30 s depois, o primeiro frame implausível já vira `LayoutMismatch`, o que contraria a RN-23 ("vários frames seguidos").
  - **L1:** sem `IsLayoutIncompatible = false;`, a fonte reconecta e lê, mas continua dizendo que está incompatível. Isso descumpre o contrato de `ITelemetrySource` (`ITelemetrySource.cs:32-36`), mesmo que o loop atual não chegue a perceber.
- **Por que é Bloqueante:** mutante sobrevivente em código novo. O L4 muda o comportamento da RN-23.
- **Sugestão de correção:** em `LmuConnectionTests`, levar a fonte a `LayoutMismatch`, desconectar, deixar a memória plausível, reconectar e conferir o flag `false`. Depois, quebrar a invariante de novo e conferir que os primeiros frames ainda devolvem `NoNewData`. Fazer o mesmo para a recusa por tamanho.

### 🟡 Importantes

#### R-02 — A validação no jogo continua pendente

- **Eixo:** 3. Aderência ao spec / 5. Qualidade
- **Referência cruzada:** RN-23
- **Evidência:** `docs/telemetry/lmu.md:56`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:83` e `:220-224`
- **Descrição:** ninguém confirmou no LMU real a capacidade do `LMU_Data` nem os valores das guardas nas transições de sessão.
- **Sugestão de correção:** rodar o roteiro no LMU antes da release.

---

## Cobertura por RN (Implementa)

### RN-23

- **Como foi implementada:**
  - **Tamanho:** `LmuTelemetrySource.cs:82-88`.
  - **Invariantes:** `:216-225`, contadas em `:144-157`.
  - **Resets ao conectar:** `:104-105`, sem teste (R-01).
  - **Aviso no loop:** `TelemetryPump.cs:117-124`, `:189-192`.
  - **Texto:** `StatusText.cs:20-23`.
- **Asserções:**
  - `Assert.True(source.IsLayoutIncompatible)` (`LmuConnectionTests.cs:47`, `:75`)
  - `Assert.Equal(ReadResult.LayoutMismatch, …)` (`:64`, `:120`)
  - `Assert.NotEqual(ReadResult.LayoutMismatch, …)` (`:200`)
  - aviso na reconexão do loop (`TelemetryPumpTests.cs:75-76`, `:87-88`, `:93`)
- **Status:** ⚠️ Implementada; falta o teste da reconexão do adaptador (R-01).

## Cobertura por CA (Valida)

### CA-21

- **Testes e asserções:**
  - **Tamanho:** `LmuConnectionTests.cs:45-47`, `:74-75`.
  - **Invariantes:** `:59-64`, `:115-120`, `:200`.
  - **Não lê:** `TelemetryPumpTests.cs:61-62`, `:70`.
  - **Aviso:** `TelemetryPumpTests.cs:43-76`, `StatusTextTests.cs:31-33`.
- **Status:** ⚠️ Parcial (R-01).

---

## Sensor de discriminação

- **Profundidade:** completa, com 16 mutações: P6 reaplicada, 11 novas no `TelemetryPump` e 4 no `LmuTelemetrySource`.
- **Isolamento:** worktree em `D:\rs-sensor-t13r6`, removida ao final. O `git status` da árvore real ficou igual ao de antes.
- **Ambiente:** algumas execuções logo depois de recompilar foram bloqueadas pelo Controle de Aplicativo do Windows. Essas execuções foram descartadas e repetidas.
- **Resultado:** 14 mortos e 2 sobreviventes.

| # | Arquivo:linha | Mutação | Morto? |
|---|---|---|---|
| P6 | `TelemetryPump.cs:105` | O aviso some ao reconectar | ✅ |
| N1 | `TelemetryPump.cs:85-89` | Sem a limpeza do aviso do jogo desligado | ✅ |
| N2 | `TelemetryPump.cs:96` | A tentativa passa a cada 30 s | ✅ |
| N3 | `TelemetryPump.cs:104` | O prazo não começa na conexão | ✅ |
| N4 | `TelemetryPump.cs:137` | O prazo não recomeça com dado novo | ✅ |
| N5 | `TelemetryPump.cs:119` | `NotConnected` acende o aviso | ✅ |
| N6 | `TelemetryPump.cs:84` | A frequência não zera | ✅ |
| N7 | `TelemetryPump.cs:106` | Não avisa a conexão | ✅ |
| N8 | `TelemetryPump.cs:111` | Jogo desligado sem `Disconnect()` | ✅ |
| N9 | `TelemetryPump.cs:156` | `>=` → `>` na janela de 1 s | ✅ |
| N10 | `TelemetryPump.cs:130` | O aviso some com qualquer leitura | ✅ |
| N11 | `TelemetryPump.cs:193-197` | Sem a limpeza "o jogo fechou" | ✅ |
| L1 | `LmuTelemetrySource.cs:105` | O flag não é apagado na conexão | ❌ R-01 |
| L2 | `LmuTelemetrySource.cs:112` | O flag não é apagado quando o jogo fecha | ✅ |
| L3 | `LmuTelemetrySource.cs:153` | O `LayoutMismatch` não marca o flag | ✅ |
| L4 | `LmuTelemetrySource.cs:104` | A contagem não zera na conexão | ❌ R-01 |

---

## Cobertura por UI (Telas)

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `UI-01.layoutIncompativel` | Sim | ✅ | `src/RaceSpotter.App/App.cs:159-161`, `src/RaceSpotter.Runtime/StatusText.cs:20-23` |
| `UI-02.layoutIncompativel` | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:48-51`, `tests/RaceSpotter.Runtime.Tests/StatusTextTests.cs:31-33` |

---

## Verificação da Decisão Arquitetural

### ADR-003

- **Implementação:** o contrato ganhou `IsLayoutIncompatible`; a validação fica no adaptador, só com leitura; o loop só consome o resultado.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:32-36`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:77`, `:82-88`, `:216-225`; `src/RaceSpotter.Runtime/TelemetryPump.cs:117-124`, `:189-192`
- **Conformidade:** ✅

---

## Round anterior

Comparação com `REVIEW-T-13-2026-12-01-round5.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (aviso na reconexão, P6) | ✅ Resolvido | `TelemetryPumpTests.cs:75-76`, `:87-88`, `:91-93`; P6 derruba 2 testes |
| R-02 (validação no jogo) | ⚠️ Persiste | Ver R-02 deste round |
| R-03 (limpeza redundante) | ✅ Resolvido | Removida (`TelemetryPump.cs:178-182`); o N1 confirma o caminho que ficou |

---

## Conclusão

O `TelemetryPump` está bem discriminado. A lacuna que resta é a reconexão da mesma fonte do LMU depois de um estado incompatível.

**Próximos passos sugeridos:**
- Resolver o R-01 com asserções de reconexão em `LmuConnectionTests`.
- Validar no LMU real (R-02) antes da release.
