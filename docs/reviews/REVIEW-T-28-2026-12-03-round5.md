# Review: T-28 — Assinatura de código pela SignPath Foundation

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md` (RN-36, CA-32)
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-007)
> **Reviewer:** Claude (skill `reviewer-leanwork`), verificador independente
> **Data:** 2026-12-03
> **Round:** 5 (HEAD `2bf995d`, base `main`)
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O commit `2bf995d` corrige os dois itens do round 4: S10 morre (o self-test chama o script sem arquivos nos dois modos e confere a mensagem) e, com `PositionalBinding = $false`, um caminho solto não cai mais em `-Store`. Os testes das guardas conferem a mensagem do erro, então os mutantes que eram equivalentes "na saída" no round 4 agora morrem. O sensor rodou 23 mutantes, todos mortos. Sobrou uma Sugestão de documentação. O `Status: Bloqueado` continua certo, porque falta a aprovação da SignPath.

| Severidade | Quantidade |
|---|---|
| Bloqueante | 0 |
| Importante | 0 |
| Sugestão | 1 |
| **Total** | **1** |

| Item | Esperado | Entregue | Status |
|---|---|---|---|
| RN-36 | Authenticode em todos os executáveis | Portão em `release.yml:142-151` e `vpk-verify.ps1:148-157` | ⏳ não verificável |
| CA-32 | O SAC não bloqueia | Itens 25 a 28 de `docs/testes/manual.md` | ⏳ não verificável |
| ADR-007 | SignPath, duas passadas | Respeitada (`proposta-arquitetural.md:237`, `:248`) | ✅ |
| Critério 1 | `Valid` em todos os executáveis | Portão testado pelo ponto de entrada | ✅ lógica / ⏳ release real |
| Critério 2 | A CI prova as duas passadas | `ci.yml:103-107`, run 47232599048 verde | ✅ |
| Critério 3 | O SAC não bloqueia | Roteiro manual escrito | ⏳ não verificável |
| Testes prometidos | `vpk-sign -SelfTest` e `vpk-verify -SelfTest` | 21 e 15 casos | ✅ |

---

## Contexto da implementação

### Stack detectada
- C#/.NET 10 NativeAOT, Avalonia 12, Velopack (vpk 1.2.161), GitHub Actions `windows-latest`, PowerShell 7 nos workflows e 5.1 local.
- **Fonte:** `CLAUDE.md` da raiz e ADR-007.

### Padrões aplicados
- "Scripts da CI têm modo `-SelfTest`": cumprido.
- "Condição composta: testar cada operando isolado": os operandos de `vpk-sign.ps1:148` e `vpk-verify.ps1:148` têm teste isolado.
- Catálogo .NET: nenhum item se aplica; token só em `secrets.SIGNPATH_API_TOKEN`. ✅

### Escopo do diff
- 15 arquivos, +1121 / −18, 9 commits; correções deste round em `2bf995d`.

---

## Round anterior

Comparação com `REVIEW-T-28-2026-12-03-round4.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (round 4) | ✅ Resolvido | Casos em `vpk-sign.ps1:135-136`; S10, S10b e S13 morrem; defesa extra em `ci.yml:105-106` |
| R-02 (round 4) | ✅ Resolvido | `vpk-sign.ps1:23`; S14 morre em `:138-139` |

---

## Findings detalhados

### 🔴 Bloqueantes
Nenhum.

### 🟡 Importantes
Nenhum.

### 🟢 Sugestões

#### R-01 — O Bloqueio do plano ainda cita o R-01 do round 4
- **Severidade:** Sugestão
- **Eixo:** 2. Rastreabilidade
- **Evidência:** `docs/plans/PLAN-001-spotter-por-voz.md:851`
- **Descrição:** o R-01 do round 4 foi resolvido; o texto dá a impressão de um bloqueio de código, quando o único motivo é a aprovação da SignPath.
- **Recomendação:** deixar no `Bloqueio:` só a pendência da SignPath.

---

## Rastreabilidade
- `check_commit.py`: 0 erros e 0 avisos nos 9 commits; sem coautoria. ✅
- Portas de mão única batem com o diff (`release.yml:47-48`, `:92-93`, `:136-137`). ✅
- `Status: Bloqueado` com motivo explícito. ✅

## Cobertura por RN / CA

| ID | Evidência | Status |
|---|---|---|
| RN-36 | `vpk-sign.ps1:45-69`, `:148-154`; `vpk-verify.ps1:148-157`; asserção `vpk-sign.ps1:129` | ✅ lógica / ⏳ release real |
| CA-32 | `docs/testes/manual.md` itens 25-28 | ⏳ não verificável |

---

## Sensor de discriminação

- **Profundidade:** ampliada, 23 mutantes.
- **Isolamento:** cópias em pasta temporária fora do repositório, cada mutante rodado do próprio arquivo; `git status --porcelain` vazio antes e depois.
- **Baseline:** `vpk-sign.ps1 -SelfTest` 21/21 e `vpk-verify.ps1 -SelfTest` 15/15.
- **Resultado:** 23 mortos, 0 sobreviventes, 0 equivalentes.

| # | Arquivo:linha | Mutação | Resultado |
|---|---|---|---|
| S10 | `vpk-sign.ps1:152` | `-eq 0` → `-lt 0` | ✅ |
| S10b | `vpk-sign.ps1:152` | Guarda → `$false` | ✅ |
| S13 | `vpk-sign.ps1:151` | Tira o filtro `Where-Object` | ✅ |
| S9 | `vpk-sign.ps1:148` | Tira `-not $Store` | ✅ |
| S9b | `vpk-sign.ps1:148` | Tira `-not $Mode` | ✅ |
| S14 | `vpk-sign.ps1:23` | Volta a `[CmdletBinding()]` | ✅ |
| S5 | `vpk-sign.ps1:149` | Guarda de `-DryRun` → `$false` | ✅ |
| S6 | `vpk-sign.ps1:149` | `-ne 'apply'` → `-eq 'apply'` | ✅ |
| S1 | `vpk-sign.ps1:154` | `$DryRun.IsPresent` → `$true` | ✅ |
| S1b | `vpk-sign.ps1:154` | → `$false` | ✅ |
| S11 | `vpk-sign.ps1:62` | Nunca confere a assinatura | ✅ |
| S12 | `vpk-sign.ps1:37` | `Test-SetupFile` sempre `$false` | ✅ |
| V14 | `vpk-verify.ps1:148` | Tira `-not $Version` | ✅ |
| V14b | `vpk-verify.ps1:148` | Tira `-not $ReleasesDir` | ✅ |
| V14c | `vpk-verify.ps1:148` | `-or` → `-and` | ✅ |
| V6 | `vpk-verify.ps1:55` | Nunca falha | ✅ |
| V13 | `vpk-verify.ps1:157` | Ignora `-ReportOnly` | ✅ |
| V16 | `vpk-verify.ps1:33` | Ignora a versão do nupkg | ✅ |
| V3 | `vpk-verify.ps1:34` | Tira o operando do Setup.exe | ✅ |

Fora do alcance: a guarda de `ci.yml:106` (redundante à coberta pelo S10) e os passos da SignPath no `release.yml`, que só a release real prova.

---

## Recomendação final

⚠️ **Aprovado com ressalvas.** Sem Bloqueante nem Importante. A tarefa continua `Status: Bloqueado` até a aprovação da SignPath Foundation e a primeira release assinada, que fecham o critério 1 na release real, o critério 3 e o CA-32 (roteiro manual 25 a 28).
