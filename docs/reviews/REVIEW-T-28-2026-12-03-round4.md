# Review: T-28 — Assinatura de código pela SignPath Foundation

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md` (RN-36, CA-32)
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-007)
> **Reviewer:** Claude (skill `reviewer-leanwork`), verificador independente
> **Data:** 2026-12-03
> **Round:** 4 (HEAD `9aab561`, base `main`)
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

Os dois itens do round 3 estão resolvidos: S1 morre (o self-test roda o `vpk-sign.ps1` como processo filho com e sem `-DryRun`) e o `Test-Throws` não vaza mais a saída, então V3, V7 e V8 morrem por `FAIL`. O sensor ampliado achou um sobrevivente novo na guarda "nenhum arquivo" do ponto de entrada: sem ela, o script com zero arquivos termina com exit 0 nos dois modos, e a prova da CI de que as duas passadas batem passaria em vão. O Bloqueio da tarefa pela SignPath continua legítimo.

| Severidade | Quantidade |
|---|---|
| Bloqueante | 1 |
| Importante | 0 |
| Sugestão | 1 |
| **Total** | **2** |

| Item | Esperado | Entregue | Status |
|---|---|---|---|
| RN-36 | Authenticode em todos os executáveis | Portão em `release.yml:142-151` e `vpk-verify.ps1:141-150` | ⏳ não verificável |
| CA-32 | O SAC não bloqueia | Itens 25-28 de `docs/testes/manual.md` | ⏳ não verificável |
| ADR-007 | SignPath, duas passadas | Respeitada (`proposta-arquitetural.md:237`, `:248`) | ✅ |
| Critério 1 | `Valid` em todos os executáveis | Portão testado; caminho sem `-DryRun` testado pelo ponto de entrada | ✅ lógica / ⏳ release real |
| Critério 2 | A CI prova as duas passadas | `ci.yml:103-104`, run 47230878059 verde; não falha com zero arquivos (R-01) | ⚠️ |
| Critério 3 | O SAC não bloqueia | Roteiro escrito | ⏳ não verificável |

---

## Contexto da implementação

### Stack detectada
- C#/.NET 10 NativeAOT, Avalonia 12, Velopack (vpk 1.2.161), GitHub Actions `windows-latest`, PowerShell 7 nos workflows e 5.1 local.
- **Fonte:** `CLAUDE.md` da raiz e ADR-007.

### Padrões aplicados
- "Scripts da CI têm modo `-SelfTest`" e "Booleano repassado ou condição composta: testar os dois valores" (`CLAUDE.md`, Testes).
- Catálogo .NET: o diff é PowerShell e YAML; nenhum item se aplica. Token só por `secrets.SIGNPATH_API_TOKEN`. ✅

### Escopo do diff
- 14 arquivos, +971 / −18, 7 commits; correções deste round em `9aab561`.

---

## Round anterior

Comparação com `REVIEW-T-28-2026-12-03-round3.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (round 3) | ✅ Resolvido | Casos em `vpk-sign.ps1:128-131` via `Test-ScriptFails` (`:77-83`); S1 e S1b morrem |
| R-02 (round 3) | ✅ Resolvido | `vpk-verify.ps1:66` com `Out-Null`; V3, V7 e V8 morrem por `FAIL` |

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — Nenhum teste cobre a guarda de "nenhum arquivo" do `vpk-sign.ps1`
- **Severidade:** Bloqueante
- **Eixo:** 4. Cobertura de teste
- **Evidência:** `.github/scripts/vpk-sign.ps1:144` (`if ($Files.Count -eq 0) { throw ... }`); os casos de ponto de entrada em `.github/scripts/vpk-sign.ps1:125-132` sempre passam um arquivo; a CI só lista os arquivos (`ci.yml:105`).
- **Descrição:** o mutante S10 (`-eq 0` → `-lt 0`) passa nos 17 casos. Com zero arquivos, o script mutado termina com exit 0 em collect e em apply `-DryRun`, e a prova do critério 2 passaria em vão (por exemplo, se o `{{file...}}` não expandir).
- **Recomendação:** casos de zero arquivos pelo ponto de entrada nos dois modos e, como defesa independente, a CI falhar com `artifacts/to-sign` vazio.

### 🟢 Sugestões

#### R-02 — Sem `PositionalBinding = $false`, um caminho pode cair em `-Store` ou `-Mode`
- **Severidade:** Sugestão
- **Eixo:** 5. Qualidade do código
- **Evidência:** `.github/scripts/vpk-sign.ps1:22-31`
- **Descrição:** chamando sem `-Store`, o caminho se liga a `$Store` e o erro sai como "nenhum arquivo", um diagnóstico enganoso.
- **Recomendação:** `[CmdletBinding(PositionalBinding = $false)]`.

---

## Rastreabilidade
- `check_commit.py`: 0 erros e 0 avisos nos 7 commits. ✅
- Portas de mão única coerentes com o diff. ✅
- Status Bloqueado com motivo explícito. ✅

## Cobertura por RN / CA

| ID | Evidência | Status |
|---|---|---|
| RN-36 | `vpk-sign.ps1:44-68`, `release.yml:70-151`; asserção `vpk-sign.ps1:128` | ⏳ não verificável; lacuna R-01 |
| CA-32 | `docs/testes/manual.md` itens 25-28 | ⏳ não verificável |

---

## Sensor de discriminação

- **Profundidade:** ampliada, 22 mutações.
- **Isolamento:** cópias em pasta temporária fora do repositório, cada mutante rodado do próprio arquivo; `git status --porcelain` vazio antes e depois.
- **Baseline:** `vpk-sign.ps1 -SelfTest` 17/17 e `vpk-verify.ps1 -SelfTest` 13/13.
- **Resultado:** 18 mortos, 1 sobrevivente, 3 equivalentes.

| # | Arquivo:linha | Mutação | Resultado |
|---|---|---|---|
| S1 | `vpk-sign.ps1:146` | `$DryRun.IsPresent` → `$true` | ✅ |
| S1b | `vpk-sign.ps1:146` | → `$false` | ✅ |
| S5 | `vpk-sign.ps1:142` | Remove a guarda de `-DryRun` com collect | ✅ |
| S6 | `vpk-sign.ps1:142` | `-ne 'apply'` → `-eq 'apply'` | ✅ |
| S7 | `vpk-sign.ps1:146` | `-eq 'collect'` → `-ne 'apply'` | ⚪ equivalente (`ValidateSet`) |
| S8 | `vpk-sign.ps1:146` | Inverte os modos | ✅ |
| S9 | `vpk-sign.ps1:141` | Remove `-not $Store` | ⚪ equivalente na saída |
| S10 | `vpk-sign.ps1:144` | Zero arquivos passa | ❌ → R-01 |
| S11 | `vpk-sign.ps1:61` | Nunca confere a assinatura | ✅ |
| S12 | `vpk-sign.ps1:36` | `Test-SetupFile` sempre `$false` | ✅ |
| M3 | `vpk-sign.ps1:41` | Pasta fixa no lugar do hash | ✅ |
| M5 | `vpk-sign.ps1:49` | Collect grava vazio | ✅ |
| S2 | `vpk-sign.ps1:63` | Falha só com `NotSigned` | ✅ |
| S4 | `vpk-sign.ps1:65` | Apply não copia | ✅ |
| V3 | `vpk-verify.ps1:34` | Tira o operando do Setup.exe | ✅ |
| V7 | `vpk-verify.ps1:34` | Tira o operando do zip | ✅ |
| V8 | `vpk-verify.ps1:34` | Tira o operando do nupkg | ✅ |
| V6 | `vpk-verify.ps1:150` | Nunca falha | ✅ |
| V13 | `vpk-verify.ps1:150` | Ignora `-ReportOnly` | ✅ |
| V14 | `vpk-verify.ps1:141` | Remove `-not $Version` | ⚪ equivalente na saída |
| V15 | `vpk-verify.ps1:54` | Falha só com `NotSigned` | ✅ |
| V16 | `vpk-verify.ps1:33` | Ignora a versão do nupkg | ✅ |

---

## Recomendação final

⛔ **Bloqueado** por R-01. A entrega está sólida: o portão final discrimina bem e a CI está verde. Manter `Status: Bloqueado` até a aprovação da SignPath.
