# Review: T-27 — Corrigir a versão dos builds da CI para ficar abaixo das releases (round 2)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-007)
> **Reviewer:** Claude (skill de review SDD v1.0)
> **Data:** 2026-12-02
> **Round:** 2
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O commit `a3a756c` resolve o R-01 e o R-02 do round 1. A tag de base agora sai da função `Select-LastRelease`, que escolhe a maior tag pela ordem SemVer, descarta pré-releases e tags que não são versão, e tem cinco casos no `-SelfTest`. Um clone raso agora falha em vez de cair em `0.0.1`. A CI da branch está verde (run 46932283579: `ci-version: casos ok`, versão `0.1.1-ci.42`, 195/195). O R-03 do round 1 continua aberto, como combinado, e depende do roteiro manual 23-24. Este round acrescenta uma sugestão nova: o filtro ficou mais largo (`v*`), e a função aceita qualquer tag que o `SemanticVersion` do PowerShell consiga ler. Não há Bloqueante nem Importante.

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 0 |
| Importante | 0 |
| Sugestão   | 2 |
| **Total**  | **2** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras implementadas (RN) | RN-28 (parte da versão da CI) | RN-28: cálculo e escolha da tag de base com asserção | ✅ |
| Cenários validados (CA) | CA-27 | ordem SemVer e escolha da base automatizadas no `-SelfTest`; a oferta no tray depende do roteiro manual 23-24, rastreado em `PLAN-001-spotter-por-voz.md:916` | ⚠️ parcial, rastreado no plano |
| Decisões base (ADR) | ADR-007 | respeitada | ✅ |
| Critérios de aceite da tarefa | 2 | "sempre menor que a próxima tag" atendido no cálculo e na escolha da base; "build instalado recebe a release" pendente da validação humana na 0.1.1 | ⚠️ |
| Testes prometidos | 1 (manual) | roteiro escrito (`docs/testes/manual.md:52-59`) e listado no plano | ✅ |

---

## Contexto da implementação

### Stack detectada

- CI/CD: GitHub Actions (`windows-latest`, `pwsh` 7)
- Empacotamento e atualização: Velopack (`vpk` 1.2.161; `Velopack.UpdateManager` com `GithubSource` no app)
- App: .NET 10 com NativeAOT
- **Fonte:** inspeção do repositório (`.github/workflows/ci.yml`, `.github/workflows/release.yml`, `global.json`, `src/RaceSpotter.App/UpdateChecker.cs`) e ADR-007

### Padrões específicos aplicados (lidos do projeto)

- Commits Conventional Commits em pt-BR com trailer `Refs:` (histórico do repositório)
- `.gitattributes`: `*.ps1 text eol=crlf`
- Scripts de CI com modo `-SelfTest` executado em todo build

> ⚠️ O projeto não tem `CLAUDE.md`. Os padrões acima foram inferidos do repositório. Além deles, aplicou-se o piso de segurança (PII em log, segredo hardcoded), sem ocorrência no diff.

### Escopo do diff

- **Diff do round (`a3a756c`):** 1 arquivo (`.github/scripts/ci-version.ps1`), +31 / -1
- **Diff acumulado contra a `main`:** 6 arquivos, +287 / -7 (inclui o relatório do round 1, `caf8ca4`)
- **Commits:** 4 (`cc15bdd`, `1469383`, `caf8ca4`, `a3a756c`). `check_commit` de `a3a756c`: 0 erro e 0 aviso, com `Refs: T-27, CA-27`
- **Portas de mão única:** a tarefa declara "nenhuma", e o round não abre nenhuma

---

## Findings detalhados

### 🔴 Bloqueantes

Nenhum.

### 🟡 Importantes

Nenhum.

### 🟢 Sugestões

#### R-01 — A escolha da base aceita qualquer tag `v*` que o `SemanticVersion` consiga ler

- **Eixo:** 5. Qualidade do código
- **Referência cruzada:** ADR-007, CA-27
- **Evidência:** `.github/scripts/ci-version.ps1:88`; `.github/scripts/ci-version.ps1:37`; `.github/workflows/release.yml:7`
- **Descrição:** o filtro do `git tag` passou de `v*.*.*` para `v*`, e a validação ficou só no `SemanticVersion.TryParse`. A forma de release definida no ADR-007 e no gatilho do `release.yml` é `vX.Y.Z`, mas a função não exige isso. Uma tag que o parser aceite e que não seja release, por exemplo `v2` como apelido de versão maior (se o parser do PowerShell 7 completar minor e patch omitidos) ou `v1.0.0+build`, entra na disputa. Se ela for a maior, os builds da CI passam a sair acima das releases reais (`2.0.1-ci.N`), que é o defeito que a tarefa corrige. O `-SelfTest` (`:65-71`) não tem caso com tag fora da forma `vX.Y.Z` além de `qualquer`, então o comportamento não está fixado nem num sentido nem no outro. Não executei o parser (sem pwsh 7 aqui), então o risco depende do comportamento exato do `TryParse`. Hoje o repositório só tem `v0.1.0`, por isso é Sugestão.
- **Sugestão de correção:** filtrar pela forma da release antes de comparar (`if ($tag -notmatch '^v\d+\.\d+\.\d+$') { continue }`), o que também torna redundante o teste de `PreReleaseLabel`. Acrescentar ao `-SelfTest` um caso `@('v1.0.0', 'v2')` → `v1.0.0`.

#### R-02 — O `-SelfTest` prova a ordem pelo comparador do PowerShell, e o consumidor é o Velopack

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** CA-27, ADR-007
- **Evidência:** `.github/scripts/ci-version.ps1:58-62`; `src/RaceSpotter.App/UpdateChecker.cs:43`
- **Descrição:** persiste o R-03 do round 1, sem mudança, como o autor decidiu. A asserção `$release -gt $ten` usa `System.Management.Automation.SemanticVersion`, e quem decide a atualização é o `UpdateManager.CheckForUpdatesAsync` do Velopack. Nos casos da tarefa os dois concordam. A prova com o comparador real é o roteiro manual 23-24, rastreado no plano.
- **Sugestão de correção:** nenhuma mudança obrigatória. Se quiser antecipar, rodar o roteiro 23-24 contra um feed local (`RACESPOTTER_UPDATE_URL`, `UpdateChecker.cs:10-11`) com uma release fictícia `0.1.1`.

---

## Cobertura por RN (Implementa)

### RN-28 — O app checa a atualização nas releases do GitHub, e é a única comunicação de rede dele. Sem rede, nada muda para o usuário (ADR-007).

- **Como foi implementada:** a checagem e o tratamento sem rede já existiam (`UpdateChecker`, fora do diff). A T-27 versiona os builds da CI como `X.Y.(Z+1)-ci.<run_number>`, abaixo da próxima release. Neste round, a base `X.Y.Z` passa a vir da maior release pela ordem SemVer (`Select-LastRelease`), e um clone raso falha antes de calcular.
- **Evidência:** `.github/scripts/ci-version.ps1:23-28`, `:33-44`, `:85-89`; `.github/workflows/ci.yml:35-42`, `:55`, `:98`
- **Asserção:** `if (-not ($ci -gt $last -and $ci -lt $next)) { throw ... }` (`.github/scripts/ci-version.ps1:27`); `if (-not ($release -gt $ten)) { throw 'a release 0.1.1 precisa ser maior que 0.1.1-ci.10' }` (`:62`); `if ($actual -ne $case.Expected) { throw ... }` com `@('v0.1.0', 'v0.10.0', 'v0.2.0') → 'v0.10.0'` e `@('v0.2.0-rc.1', 'v0.1.0') → 'v0.1.0'` (`:66-67`, `:74`). Rodou na CI da branch: `ci-version: casos ok`, versão `0.1.1-ci.42` (run 46932283579)
- **Status:** ✅ Implementada (a parte da versão)

---

## Cobertura por CA (Valida)

### CA-27 — Atualização

- **Teste:** `.github/scripts/ci-version.ps1:46-83` (`-SelfTest`, chamado em `.github/workflows/ci.yml:39`); manual `docs/testes/manual.md:52-59` (itens 23-24)
- **Evidência:** `.github/scripts/ci-version.ps1:62` (release seguinte acima do build da CI); `.github/scripts/ci-version.ps1:61` (runs em ordem numérica); `.github/scripts/ci-version.ps1:66-68` (base pela ordem SemVer, sem pré-release)
- **Asserção:** `if (-not ($ten -gt $nine)) { throw 'ci.10 precisa ser maior que ci.9' }` (`:61`); `if (-not ($release -gt $ten)) { throw ... }` (`:62`); `if ($actual -ne $case.Expected) { throw "Tags ...: esperado ..., veio ..." }` (`:74`) sobre os casos de `:66-70`
- **Cobre o cenário Gherkin completo?** Parcialmente. A ordem que torna a release "mais nova" que o build da CI está provada, agora também na escolha da base. O "Então o tray oferece instalar" depende do Velopack com o pacote real e só se verifica na 0.1.1, pelo roteiro 23-24, rastreado como validação humana em `PLAN-001-spotter-por-voz.md:916`. O "Mas sem internet" não é tocado pela tarefa (`UpdateChecker.cs:56-59`). Busca do round 1 (`grep -rniE "CA-27|CA_27|UpdateChecker|RN-28" tests/ src/ --include=*.cs`): não existe teste automatizado do fluxo de atualização. A lacuna vem de antes da T-27.
- **Status:** ⚠️ Parcialmente coberto: a ordem de versões está provada, e a oferta no tray está rastreada no plano como validação humana

---

## Sensor de discriminação

**Profundidade:** padrão (1-3)
**Isolamento:** não aplicado
**Resultado:** não executado

O sensor não rodou. Não há PowerShell 7 neste ambiente, e o Windows PowerShell 5.1 não tem `System.Management.Automation.SemanticVersion`. O Controle de Aplicativo bloqueia as DLLs de teste, e a política não foi alterada. Sem autorização de push, também não há como rodar mutantes na CI. A pré-condição existe: a suíte da branch está verde (run 46932283579, `ci-version: casos ok`, 195/195). Mas a execução não aconteceu.

Como complemento, **análise estática** (não conta como resultado do sensor):

| # | Arquivo:linha | Mutação considerada | Resultado provável (análise) |
|---|---|---|---|
| 1 | `.github/scripts/ci-version.ps1:39` | `$version -gt $best` → `$version -lt $best` | Morreria: o caso de `:66` espera `v0.10.0` e receberia `v0.1.0` |
| 2 | `.github/scripts/ci-version.ps1:38` | remover o descarte de pré-release | Morreria: o caso de `:67` espera `v0.1.0` e receberia `v0.2.0-rc.1` |
| 3 | `.github/scripts/ci-version.ps1:42` | devolver `'v0.0.0'` sem release | Morreria: o caso de `:70` espera `''` |
| 4 | `.github/scripts/ci-version.ps1:87` | remover a guarda de clone raso | Sobreviveria: o `-SelfTest` não passa por `:85-89`, e a CI usa `fetch-depth: 0`. A guarda só age quando alguém tira o `fetch-depth`, então o impacto é baixo e não vira finding |

Era o mutante 4 do round 1 (inversão do `--sort`) que sustentava o R-01 daquele round. A linha não existe mais, e a ordem agora tem asserção (mutante 1 acima).

---

## Verificação da Decisão Arquitetural

### ADR-007 — Distribuição com Velopack e releases públicas do GitHub

- **Decisão original:** Velopack gera o instalador e o feed, a tag `vX.Y.Z` dispara o `release.yml`, e o app checa a release nova pelo tray. A versão dos builds da CI precisa ficar abaixo das releases.
- **Implementação:** o build da CI continua no Velopack (`.github/workflows/ci.yml:98`) com a versão calculada. A escolha da base ignora pré-releases (`.github/scripts/ci-version.ps1:38`). A consequência do ADR descreve o esquema (`docs/architecture/proposta-arquitetural.md:248`). O `UpdateChecker` segue sendo a única comunicação de rede (`src/RaceSpotter.App/UpdateChecker.cs:35-37`).
- **Conformidade:** ✅ Respeitada. O R-01 deste round pede que o script siga a forma `vX.Y.Z` do ADR com o mesmo rigor do `release.yml`.

---

## Notas ao processo (não-findings)

- **Validação humana acumulando:** o plano tem três validações humanas pendentes de tarefas `Concluído` (`PLAN-001-spotter-por-voz.md:915-917`). Vale conferi-las juntas no gate da próxima tag (`:914`).
- **Lacuna anterior à tarefa:** o fluxo de atualização (`UpdateChecker`) não tem teste automatizado, nem o ramo "sem internet" do CA-27. Não é finding desta tarefa.
- **Padrão emergente:** o projeto não tem `CLAUDE.md`. As convenções observadas (trailer `Refs:`, nomes `CA_XX_`, scripts de CI com `-SelfTest`) poderiam ser documentadas num `CLAUDE.md` pela skill de contexto do pipeline.

---

## Round anterior

Comparação com `REVIEW-T-27-2026-12-02.md`. A numeração recomeçou neste relatório: os `R-XX` da coluna abaixo são do round anterior e não têm relação com os de mesmo número deste round.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round 1) — A descoberta da última tag não tem verificação automática | ✅ Resolvido | `Select-LastRelease` (`ci-version.ps1:33-44`) com cinco casos no `-SelfTest` (`:65-75`). O clone raso agora falha (`:87`) |
| R-02 (round 1) — Tag de pré-release vira base e gera um build da CI acima da release final | ✅ Resolvido | Pré-releases descartadas (`:38`), com casos `:67-68`. Sobra um caso vizinho, o de tags fora da forma `vX.Y.Z`: ver R-01 deste round |
| R-03 (round 1) — O `-SelfTest` prova a ordem pelo comparador do PowerShell | ⚠️ Persiste | Decisão do autor: fica para o roteiro 23-24. Ver R-02 deste round |

---

## Conclusão

O round fecha a lacuna que importava: as duas metades da garantia, a escolha da base e o cálculo, agora têm asserção no `-SelfTest`, que roda em todo build. A correção também foi além do pedido ao recusar o clone raso. O que sobra são duas sugestões. Uma pede que o filtro siga a forma `vX.Y.Z` do ADR-007. A outra é a prova com o comparador do Velopack, que já está no roteiro manual.

**Próximos passos sugeridos:**

- Considerar o R-01 (uma linha de filtro e um caso no `-SelfTest`) nesta tarefa ou na próxima que mexer na CI.
- Rodar os itens 23-24 do roteiro manual na 0.1.1 antes de anunciar a release.
