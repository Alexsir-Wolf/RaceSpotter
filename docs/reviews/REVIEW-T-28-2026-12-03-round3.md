# Review: T-28 — Assinatura de código pela SignPath Foundation

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md` (RN-36, CA-32)
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-007)
> **Reviewer:** Claude (skill `reviewer-leanwork`), verificador independente
> **Data:** 2026-12-03
> **Round:** 3 (HEAD `c0d4979`, base `main`)
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

Os três Bloqueantes e as duas Sugestões do round 2 foram resolvidos: V3, V4 e V6 morrem, e o self-test do `vpk-verify.ps1` tem 13 casos, com PE real sem assinatura (`NotSigned`), PE alterado (`HashMismatch`), o script rodado como processo filho e a falta de cada container. A CI do HEAD (run 47229345408) está verde.

O sensor achou um sobrevivente novo, no mesmo padrão do R-02 do round 2, no `vpk-sign.ps1`: o ponto de entrada repassa `$DryRun.IsPresent` ao `Invoke-Apply`, e trocar por `$true` passa no self-test e na CI. O risco em produção é contido pelo `vpk-verify.ps1`, mas é mutante sobrevivente. O Bloqueio da tarefa pela SignPath continua legítimo.

| Severidade | Quantidade |
|---|---|
| Bloqueante | 1 |
| Importante | 0 |
| Sugestão | 1 |
| **Total** | **2** |

| Item | Esperado | Entregue | Status |
|---|---|---|---|
| RN-36 | Authenticode em todos os executáveis | Portão em `release.yml:142-151`, 12/12 mutantes mortos no `vpk-verify.ps1` | ⏳ não verificável |
| CA-32 | O SAC não bloqueia | Itens 25-28 em `docs/testes/manual.md` | ⏳ não verificável |
| ADR-007 | SignPath, duas passadas | Respeitada (`proposta-arquitetural.md:237`, `:248`) | ✅ |
| Critério 1 | `Valid` em todos os executáveis | Portão testado de ponta a ponta; troca sem `-DryRun` não testada no ponto de entrada (R-01) | ⚠️ |
| Critério 2 | A CI prova as duas passadas | `ci.yml:103-104`, run verde; M3 e M5 morrem | ✅ |
| Critério 3 | O SAC não bloqueia | Roteiro escrito | ⏳ não verificável |

---

## Contexto da implementação

### Stack detectada
- C#/.NET 10 NativeAOT, Avalonia 12, Velopack (vpk 1.2.161), GitHub Actions `windows-latest`, PowerShell 7 nos workflows e 5.1 local.
- **Fonte:** `CLAUDE.md` da raiz e ADR-007.

### Padrões aplicados
- "Scripts da CI têm modo `-SelfTest` com casos fixos" e "Booleano repassado: testar os dois valores" (`CLAUDE.md`, Testes).
- Conventional Commits pt-BR com `Refs:`, sem coautoria.

### Escopo do diff
- 13 arquivos, +816 / −18, 5 commits; correções deste round em `c0d4979`.

---

## Round anterior

Comparação com `REVIEW-T-28-2026-12-03-round2`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (round 2) | ✅ Resolvido | Filtro em `vpk-verify.ps1:45`; `.dll` contada (`:110`); caso de DLL sem assinatura (`:122-123`). V4 morre |
| R-02 (round 2) | ✅ Resolvido | `Test-ScriptFails` em `vpk-verify.ps1:91-100`; V6 morre |
| R-03 (round 2) | ✅ Resolvido | Caso em `vpk-verify.ps1:128-129`; V3 morre (por queda de binding, R-02 deste round) |
| R-04 (round 2) | ✅ Resolvido | PE sem assinatura (`:72`, asserção `:116`) e `HashMismatch` (`:76`, `:125`) |
| R-05 (round 2) | ✅ Resolvido | `CLAUDE.md:35`; plano `:883` |

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — O caminho sem `-DryRun` do `vpk-sign.ps1` não é testado pelo ponto de entrada
- **Severidade:** Bloqueante
- **Eixo:** 4. Cobertura de teste
- **Evidência:** `.github/scripts/vpk-sign.ps1:125` (`Invoke-Apply $Store $Files $DryRun.IsPresent`); o self-test em `.github/scripts/vpk-sign.ps1:108-111` passa `$false` à mão; a CI chama só com `-DryRun` (`ci.yml:104`).
- **Descrição:** o mutante S1 (`$DryRun.IsPresent` → `$true`) passa nos 10 casos e na CI. O valor `$false`, que é o da release, só seria exercido na primeira release real. O `vpk-verify.ps1` ainda barraria a publicação, mas a falha cedo e com diagnóstico se perde.
- **Recomendação:** rodar o próprio script como processo filho com `-Mode apply` e uma cópia sem assinatura, esperando falha; com `-DryRun`, esperar sucesso e o conteúdo trocado.

### 🟢 Sugestões

#### R-02 — `Test-Throws` vaza a saída do bloco
- **Severidade:** Sugestão
- **Eixo:** 4. Cobertura de teste
- **Evidência:** `.github/scripts/vpk-verify.ps1:66`
- **Descrição:** quando o bloco não lança, as linhas dele saem junto com `$false`, e o `Assert [bool]` quebra com erro de binding em vez de imprimir `FAIL`.
- **Recomendação:** `try { & $Block | Out-Null; return $false } catch { return $true }`.

---

## Rastreabilidade
- `check_commit.py`: 0 erros e 0 avisos nos 5 commits. ✅
- Portas de mão única coerentes com o diff. ✅
- Status Bloqueado com motivo explícito. ✅

## Cobertura por RN / CA

| ID | Evidência | Status |
|---|---|---|
| RN-36 | `vpk-sign.ps1:44-67`, `release.yml:70-159`, `vpk-verify.ps1:144-150`; asserções `vpk-verify.ps1:119`, `:123`, `:125` | ⏳ não verificável; lacuna R-01 |
| CA-32 | `docs/testes/manual.md` itens 25-28 | ⏳ não verificável |

---

## Sensor de discriminação

- **Profundidade:** ampliada, 18 mutações.
- **Isolamento:** cópias em pasta temporária fora do repositório, cada mutante rodado a partir do próprio arquivo; `git status --porcelain` vazio antes e depois.
- **Baseline:** `vpk-sign.ps1 -SelfTest` 10/10 e `vpk-verify.ps1 -SelfTest` 13/13 no PowerShell 5.1.
- **Resultado:** 17/18 mortos.

| # | Arquivo:linha | Mutação | Morto? |
|---|---|---|---|
| V1 | `vpk-verify.ps1:33` | Ignora a versão do nupkg | ✅ |
| V2 | `vpk-verify.ps1:54` | Falha só com `NotSigned` | ✅ |
| V3 | `vpk-verify.ps1:34` | Tira o operando do Setup.exe | ✅ (binding, R-02) |
| V4 | `vpk-verify.ps1:45` | Confere só `.exe` | ✅ |
| V5 | `vpk-verify.ps1:41` | Não extrai o zip portátil | ✅ |
| V6 | `vpk-verify.ps1:150` | Nunca falha | ✅ |
| V7 | `vpk-verify.ps1:34` | Tira o operando do zip | ✅ (binding, R-02) |
| V8 | `vpk-verify.ps1:34` | Tira o operando do nupkg | ✅ (binding, R-02) |
| V9 | `vpk-verify.ps1:38` | Não confere o Setup.exe | ✅ |
| V10 | `vpk-verify.ps1:55` | Ignora `-ReportOnly` | ✅ |
| V11 | `vpk-verify.ps1:45` | Sem `-Recurse` | ✅ |
| V12 | `vpk-verify.ps1:28` | Status fixo `'Valid'` | ✅ |
| M3 | `vpk-sign.ps1:57` | Busca por nome | ✅ |
| M5 | `vpk-sign.ps1:49` | Collect grava vazio | ✅ |
| S1 | `vpk-sign.ps1:125` | `$DryRun.IsPresent` → `$true` | ❌ → R-01 |
| S2 | `vpk-sign.ps1:63` | Falha só com `NotSigned` | ✅ |
| S3 | `vpk-sign.ps1:36` | Padrão do Setup.exe errado | ✅ |
| S4 | `vpk-sign.ps1:65` | Apply não copia | ✅ |

---

## Recomendação final

⛔ **Bloqueado:** R-01 é mutante sobrevivente no código novo. O portão final discrimina bem (12/12). Manter `Status: Bloqueado` até a aprovação da SignPath.
