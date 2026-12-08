# Review: T-29 — Medir o desempenho e reduzir a memória depois de abrir a janela

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** PRD-001 (RN-30, RN-32, RN-33, RN-35 e CA-31)
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (3.1 Desempenho, ADR-002, ADR-006)
> **Reviewer:** Claude (skill `reviewer-leanwork`)
> **Data:** 2026-12-08
> **Round:** 2
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O commit `48454a2` resolve os quatro itens do round anterior:
- **R-01 e R-02:** com o jogo conectado, a limpeza só pede uma coleta em segundo plano e não reduz o working set. A coleta compactadora e a redução ficam para quando não há jogo.
- **R-03:** o objeto `Process` agora é descartado.
- **R-04:** a decisão foi para o `Runtime`, com teste dos dois valores.

O roteiro de medição mede 5 min no tráfego depois de fechar a janela e registra a pausa de GC. A CI ficou verde no run 48116426768 (build, testes e publicação AOT).

O código não tem mais Bloqueante. A ressalva é a de sempre desta tarefa: o CA-31 só fecha com a medição. Ela depende da assinatura (T-28), porque o Controle Inteligente de Aplicativos da máquina de referência não abre o app sem ela. A tarefa continua em `Bloqueado` e não deve ir para a `main` antes da medição.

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
| Regras implementadas (RN) | RN-30, RN-32, RN-33, RN-35 | RN-33 implementado sem afetar o RN-30; RN-30 e RN-32 no roteiro | ⚠️ a medir |
| Cenários validados (CA) | CA-31 | Roteiro pronto | ⚠️ não coberto até a medição |
| Decisões base (ADR) | ADR-002, ADR-006 | Respeitadas | ✅ |
| Critérios de aceite da tarefa | 1 | 0 (depende da medição) | ⚠️ |
| Testes prometidos | Roteiro de medição | Roteiro + `MemoryTrimPolicyTests` | ✅ |

---

## Round anterior

Comparado com `REVIEW-T-29-2026-12-08.md`:

| Item | Situação | Evidência |
|------|----------|-----------|
| R-01 (round anterior) — coleta bloqueante na sessão | ✅ Resolvido | `src/RaceSpotter.App/MemoryTrim.cs:55-68`: o caminho `Full` (bloqueante e compactador) só roda com `MemoryTrimMode.Full`; o `Background` usa `GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false)`. O modo vem de `MemoryTrimPolicy.For(gameConnected())`, lido na hora da limpeza (`MemoryTrim.cs:36`), com `_service?.Status.Connected` (`App.cs:199`) |
| R-02 (round anterior) — redução do working set na sessão e medição distorcida | ✅ Resolvido | `SetProcessWorkingSetSizeEx` só no caminho `Full` (`MemoryTrim.cs:63`); roteiro com 5 min no tráfego, bytes privados e `audioprobe` depois (`docs/testes/desempenho.md:21-24`) |
| R-03 (round anterior) — `Process` sem `Dispose` | ✅ Resolvido | `using var self = Process.GetCurrentProcess();` e `self.Refresh()` (`MemoryTrim.cs:50`, `:71`) |
| R-04 (round anterior) — decisão sem teste no `App` | ✅ Resolvido | `src/RaceSpotter.Runtime/MemoryTrimPolicy.cs:20-21`; testes nos dois valores (ver Cobertura) |

---

## Findings detalhados

### 🟢 Sugestões

#### R-01 — A limpeza completa não roda quando o jogo desconecta depois

- **Eixo:** 3. Aderência ao spec
- **Referência cruzada:** RN-33
- **Evidência:** `src/RaceSpotter.App/MemoryTrim.cs:28-39`
- **Descrição:** se a janela fecha com o jogo conectado, a limpeza roda uma vez, em segundo plano, e não volta a rodar quando o jogo fecha. O heap fica sem compactação até a próxima coleta natural. Não afeta a meta durante a sessão (o roteiro mede o patamar real), só deixa memória que daria para devolver depois.
- **Sugestão de correção:** se a medição mostrar o processo perto de 150 MB, agendar o modo `Full` também na desconexão (`OnConnectionChanged(false)`), quando a janela tiver sido aberta na sessão.

---

## Cobertura por RN (Implementa)

| RN | Onde | Status |
|----|------|--------|
| RN-30 | Sem pausa bloqueante nem redução do working set na sessão (`MemoryTrim.cs:54-68`); `audioprobe` no roteiro | ⚠️ a medir |
| RN-32 | `tools/measure-process.ps1:33` | ⚠️ a medir |
| RN-33 | `SettingsWindow.cs:80-82`, `MemoryTrim.cs`, `Program.cs` (Skia 16 MB) | ⚠️ implementado, a medir |
| RN-35 | Sem mudança; sonda da CI | ✅ |

## Cobertura por CA (Valida)

| CA | Evidência | Status |
|----|-----------|--------|
| CA-31 | Roteiro em `docs/testes/desempenho.md`, tabela de resultados vazia. Buscados "CA_31", "CA-31" e "desempenho" em `tests/`: nenhum teste automatizado, como o plano prevê | ❌ não coberto até a medição |

Testes da decisão nova (técnicos, sem prefixo `CA_`):
- `tests/RaceSpotter.Runtime.Tests/MemoryTrimPolicyTests.cs:9`: `Assert.Equal(MemoryTrimMode.Background, MemoryTrimPolicy.For(gameConnected: true));`
- `tests/RaceSpotter.Runtime.Tests/MemoryTrimPolicyTests.cs:15`: `Assert.Equal(MemoryTrimMode.Full, MemoryTrimPolicy.For(gameConnected: false));`

## Rastreabilidade

- `check_commit.py` com o plano: 0 erros no `48454a2`.
- Comentários citam RN-33, T-29 e ADR-002.

## Sensor de discriminação

A suíte está verde na CI (run 48116426768). O sensor não rodou localmente, porque o Controle de Aplicativo desta máquina bloqueia as DLLs de teste. A análise foi feita por leitura, contra as mutações plausíveis de `MemoryTrimPolicy.For`:
- inverter o ternário: morre nos dois testes;
- devolver sempre `Full`: morre no primeiro;
- devolver sempre `Background`: morre no segundo.

O código do `App` (chamada ao GC e ao kernel32) segue sem harness, como o restante do `App`.

## Lacunas

- A medição do CA-31 depende da assinatura (T-28) ou de outra máquina com o LMU.
