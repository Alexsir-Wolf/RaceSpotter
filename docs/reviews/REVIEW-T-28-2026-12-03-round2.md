# Review: T-28 — Assinatura de código pela SignPath Foundation

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md` (RN-36, CA-32)
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-007)
> **Reviewer:** Claude (skill `reviewer-leanwork`), verificador independente
> **Data:** 2026-12-03
> **Round:** 2 (HEAD `0e618ad`, base `main`)
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

Os 8 itens do round 1 foram resolvidos: M3 e M5 morrem, o `vpk-verify.ps1` ganhou `-SelfTest`, o `release.yml` tem `actions: read` e usa a action v3, a conferência roda com `-ReportOnly` sem assinatura, os scripts têm BOM e o roteiro manual tem o CA-32. A CI do HEAD (run 47227398790) está verde.

O problema está no self-test novo do `vpk-verify.ps1`, o último portão da release. Três mutantes sobreviveram: a conferência deixar de olhar as DLLs (V4), o script deixar de falhar sem `-ReportOnly` (V6) e deixar de exigir o Setup.exe (V3). O Bloqueio da tarefa pela SignPath continua legítimo.

| Severidade | Quantidade |
|---|---|
| Bloqueante | 3 |
| Importante | 0 |
| Sugestão | 2 |
| **Total** | **5** |

| Item | Esperado | Entregue | Status |
|---|---|---|---|
| RN-36 | Authenticode em todos os executáveis | Portão em `release.yml:142-151`; resultado só na release real | ⏳ não verificável |
| CA-32 | O SAC não bloqueia | Itens 25-28 em `docs/testes/manual.md:61-70` | ⏳ não verificável |
| ADR-007 | SignPath, duas passadas | Respeitada (`proposta-arquitetural.md:237`, `:248`) | ✅ |
| Critério 1: `Valid` em todos os executáveis | `vpk-verify.ps1` | Portão ligado; self-test não discrimina DLLs, ponto de entrada e Setup (R-01 a R-03) | ⚠️ |
| Critério 2: a CI prova as duas passadas | Ensaio `-DryRun` | `ci.yml:103-104`, run verde; M3 e M5 morrem | ✅ |
| Critério 3: o SAC não bloqueia | Teste manual | Roteiro escrito | ⏳ não verificável |

---

## Contexto da implementação

### Stack detectada
- C#/.NET 10 NativeAOT, Avalonia 12, Velopack (vpk 1.2.161), GitHub Actions `windows-latest`, PowerShell 7 nos workflows e 5.1 local.
- **Fonte:** `CLAUDE.md` da raiz e ADR-007.

### Padrões aplicados
- "Scripts da CI têm modo `-SelfTest` com casos fixos" (`CLAUDE.md:56`).
- "Booleano repassado ou condição composta: testar os dois valores, ou cada operando isolado" (`CLAUDE.md`, Testes).
- Conventional Commits pt-BR com `Refs:`, sem coautoria; DoD com roteiro manual e documentação.

### Escopo do diff
- 12 arquivos, +631 / −18, 3 commits (`919954a`, `703cc6e`, `0e618ad`).

---

## Round anterior

Comparação com `docs/reviews/REVIEW-T-28-2026-12-03.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (round 1) | ✅ Resolvido | Asserções em `vpk-sign.ps1:86-87` e `:94`; M5 morre |
| R-02 (round 1) | ✅ Resolvido | Caso em `vpk-sign.ps1:97-101`; M3 morre |
| R-03 (round 1) | ✅ Resolvido | `release.yml:13` |
| R-04 (round 1) | ✅ Resolvido, com lacunas | `vpk-verify.ps1:59-104`, em `ci.yml:99`; lacunas viram R-01 a R-03 deste round |
| R-05 (round 1) | ✅ Resolvido | `docs/testes/manual.md:61-70` |
| R-06 (round 1) | ✅ Resolvido | `release.yml:88` e `:128`; inputs conferidos no `action.yml@v3` |
| R-07 (round 1) | ✅ Resolvido | `release.yml:142-151` |
| R-08 (round 1) | ✅ Resolvido | Os três scripts com BOM |

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — O self-test do `vpk-verify.ps1` não prova que as DLLs são conferidas
- **Severidade:** Bloqueante
- **Eixo:** 4. Cobertura de teste
- **Evidência:** filtro em `.github/scripts/vpk-verify.ps1:44` (`-Include *.exe, *.dll`); fixtures em `.github/scripts/vpk-verify.ps1:81-82` e `:90` só com `.exe`.
- **Descrição:** o mutante V4 (`-Include *.exe`) passa nos 6 casos. O pacote real tem três DLLs de terceiros, e só esta conferência prova a cada release que elas estão assinadas.
- **Recomendação:** pôr uma `.dll` sem assinatura num container e esperar `throw`; contar uma `.dll` assinada nas linhas.

#### R-02 — O ponto de entrada do `vpk-verify.ps1` não é testado
- **Severidade:** Bloqueante
- **Eixo:** 4. Cobertura de teste
- **Evidência:** `.github/scripts/vpk-verify.ps1:106-115`; o self-test em `.github/scripts/vpk-verify.ps1:86-97` chama as funções direto.
- **Descrição:** o mutante V6 (`Assert-Signed $rows $true`) passa no self-test e na CI, que só chama com `-ReportOnly`. Com ele, o `release.yml:151` publicaria binários sem assinatura.
- **Recomendação:** chamar o próprio script como processo filho, esperando falha sem `-ReportOnly` e sucesso com ele.

#### R-03 — A exigência do Setup.exe não tem teste isolado
- **Severidade:** Bloqueante
- **Eixo:** 4. Cobertura de teste
- **Evidência:** condição em `.github/scripts/vpk-verify.ps1:34`; casos em `:95` e `:97` cobrem só o nupkg e o zip.
- **Descrição:** o mutante V3, sem o operando do Setup.exe, passa nos 6 casos, contra a regra de testar cada operando isolado.
- **Recomendação:** com zip e nupkg presentes e sem o Setup.exe, esperar `throw`.

### 🟢 Sugestões

#### R-04 — O executável "sem assinatura" do fixture não é um PE
- **Severidade:** Sugestão
- **Eixo:** 4. Cobertura de teste
- **Evidência:** `.github/scripts/vpk-verify.ps1:74`
- **Descrição:** o arquivo de texto devolve `UnknownError`, não `NotSigned`, que é o status real dos binários sem assinatura.
- **Recomendação:** usar um PE real sem assinatura ou acrescentar um caso com `HashMismatch`.

#### R-05 — `CLAUDE.md` e plano não citam o `vpk-verify.ps1 -SelfTest`
- **Severidade:** Sugestão
- **Eixo:** 1. Aderência ao plano / DoD
- **Evidência:** `CLAUDE.md:33-34`; `docs/plans/PLAN-001-spotter-por-voz.md:882`
- **Recomendação:** acrescentar o comando e o item em "Testes a escrever".

---

## Rastreabilidade
- `check_commit.py`: 0 erros e 0 avisos em `919954a`, `703cc6e` e `0e618ad`. ✅
- Portas de mão única coerentes com o `release.yml` (`SIGNPATH_ORGANIZATION_ID`). ✅
- Status Bloqueado com motivo explícito. ✅

## Cobertura por RN / CA

| ID | Evidência | Status |
|---|---|---|
| RN-36 | `vpk-sign.ps1:44-67`, `release.yml:86-151`; asserção `vpk-verify.ps1:92` | ⏳ resultado só na release real; lacunas R-01 a R-03 |
| CA-32 | `docs/testes/manual.md:61-70` | ⏳ não verificável |

---

## Sensor de discriminação

- **Isolamento:** cópias em pasta temporária fora do repositório; `git status --porcelain` vazio antes e depois.
- **Suíte .NET:** não roda nesta máquina; o diff não toca código .NET.
- **Baseline:** `vpk-sign.ps1 -SelfTest` 10/10 e `vpk-verify.ps1 -SelfTest` 6/6 no PowerShell 5.1.
- **Resultado:** 5/8 mortos.

| # | Arquivo:linha | Mutação | Morto? |
|---|---|---|---|
| M3 | `vpk-sign.ps1:57` | Busca por nome, ignora o hash | ✅ |
| M5 | `vpk-sign.ps1:49` | Collect grava arquivo vazio | ✅ |
| V1 | `vpk-verify.ps1:33` | Ignora a versão no filtro do nupkg | ✅ |
| V2 | `vpk-verify.ps1:53` | Falha só com `NotSigned` | ✅ (só porque o fixture dá `UnknownError`, R-04) |
| V3 | `vpk-verify.ps1:34` | Tira o operando do Setup.exe | ❌ → R-03 |
| V4 | `vpk-verify.ps1:44` | Confere só `*.exe` | ❌ → R-01 |
| V5 | `vpk-verify.ps1:41` | Não extrai o zip portátil | ✅ |
| V6 | `vpk-verify.ps1:115` | Nunca falha | ❌ → R-02 |

---

## Recomendação final

⛔ **Bloqueado:** R-01, R-02 e R-03 são mutantes sobreviventes no portão final da release. O desenho de duas passadas, a ordem do `release.yml` e a troca por hash estão corretos e bem testados. Manter `Status: Bloqueado` até a aprovação da SignPath.
