# Review: T-01 — Carregamento defensivo de pacotes

> **Plano de referência:** `docs/plans/PLAN-003-pacotes-de-voz-de-terceiros.md`
> **PRD de referência:** `docs/prds/PRD-003-pacotes-de-voz-de-terceiros.md` (RN-69, CA-70)
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-010)
> **Reviewer:** Claude (verificador em sub-agente, contexto limpo)
> **Data:** 2026-12-08
> **Round:** 2
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O round 2 resolve o Bloqueante do round 1 e a maior parte dos Importantes:
- `ReadBounded` ficou `internal` e tem teste direto, acima do limite e exatamente no limite;
- o teste do zip forjado registra que o .NET corta a descompressão no tamanho declarado;
- há testes novos para 200 MB, para 10 MB no pacote em pasta e para a ordem "caminhos antes de clipes";
- o log tem asserção sobre o motivo e é saneado (`ForLog`);
- os pacotes oficiais são carregados por um teste.

CI verde no run 48196279854 (commit df3edc5): 247 testes, 0 falhas. Resta uma divergência entre código e ADR sobre o momento da checagem do tamanho declarado (R-01), além de duas lacunas menores de teste.

| Severidade | Quantidade |
|---|---|
| Bloqueante | 0 |
| Importante | 1 |
| Sugestão | 2 |
| **Total** | **3** |

| Item | Esperado | Entregue | Status |
|---|---|---|---|
| Regras (RN) | RN-69 | Implementada; cada limite com teste que discrimina | ✅ |
| Cenários (CA) | CA-70 (4 linhas, log, outros carregam) | Todas cobertas com asserção | ✅ |
| ADR | ADR-010 | Respeitada, exceto o momento da checagem do tamanho declarado (R-01) | ⚠️ |
| Critérios de aceite | 2 | Os dois atendidos, com teste | ✅ |
| Testes prometidos | unit por linha do CA-70, zip forjado, integração | Todos existem | ✅ |

---

## Contexto da implementação

### Stack detectada
- C# / .NET 10, NativeAOT win-x64, xUnit v3 na Microsoft.Testing.Platform, Concentus, System.IO.Compression.
- **Fonte:** `CLAUDE.md` da raiz e proposta arquitetural.

### Padrões aplicados
- Camadas (ADR-001), caminho crítico intocado (ADR-002), `CA_70_*` nos testes de cenário. ✅
- `Trace.Listeners` em coleção sem paralelismo (`tests/RaceSpotter.Runtime.Tests/TraceCollection.cs:4`). ✅
- Catálogo: SEC-16 (caminho) e SEC-23 (log, atendido por `ForLog` em `src/RaceSpotter.Runtime/SpotterService.cs:271`).

### Escopo do diff
- 12 arquivos, +799 / −25, 6 commits. `check_commit`: 0 erros nos seis.

---

## Findings detalhados

### 🔴 Bloqueantes

Nenhum.

### 🟡 Importantes

#### R-01 — O tamanho declarado de cada entrada é conferido clipe a clipe, não antes do primeiro clipe
- **Eixo:** 3. Aderência ao spec
- **Referência cruzada:** ADR-010, RN-69
- **Evidência:** `docs/architecture/proposta-arquitetural.md:313` diz que o tamanho declarado de cada entrada é validado "antes de ler qualquer clipe", mas a checagem fica em `src/RaceSpotter.Audio/Packs/VoicePack.cs:44` (zip) e `src/RaceSpotter.Audio/Packs/VoicePack.cs:67` (pasta), dentro da leitura de cada clipe.
- **Descrição:** num pacote com um clipe válido e outro declarando 11 MB, o válido é decodificado antes da recusa. A memória continua limitada por entrada; a divergência é de texto.
- **Sugestão:** mover a checagem para antes do laço, ou ajustar a ADR para "o tamanho declarado é conferido ao abrir cada entrada".

### 🟢 Sugestões

#### R-02 — Fronteira "exatamente 10 MB" sem teste no zip e na pasta
- **Eixo:** 4. Cobertura de teste
- **Evidência:** `src/RaceSpotter.Audio/Packs/VoicePack.cs:44` e `src/RaceSpotter.Audio/Packs/VoicePack.cs:67`; a fronteira só é testada em `tests/RaceSpotter.Audio.Tests/VoicePackSecurityTests.cs:126` (`ReadBounded`). A mutação `>` → `>=` sobrevive nas duas linhas.
- **Sugestão:** entrada de exatamente `MaxEntryBytes` por zip e por pasta, sem "maior que 10 MB" na mensagem.

#### R-03 — Ramo `UnauthorizedAccessException` sem teste
- **Eixo:** 4. Cobertura de teste
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:260`; busca `UnauthorizedAccess` nos testes sem resultado.
- **Sugestão:** extrair o filtro para um predicado `internal` e testar cada operando.

---

## Cobertura por RN (Implementa)

### RN-69 — Recusa por caminho, tamanho do pacote, tamanho da entrada e duração do clipe

- **Como foi implementada:** `VoicePackLimits.CheckRelativePath` antes do laço de clipes; limites de 200 MB, 10 MB (cabeçalho, pasta e leitura limitada) no `VoicePack.Load`; 15 s no cabeçalho do clipe.
- **Evidência:** `src/RaceSpotter.Audio/Packs/VoicePack.cs:34`, `tests/RaceSpotter.Audio.Tests/VoicePackSecurityTests.cs:29`, `:142`, `:73`, `:161`, `:117`, `:229`
- **Asserção:** `Assert.Contains("Caminho inválido", ex.Message, StringComparison.Ordinal)`; `Assert.Contains("Pacote maior que 200 MB", ex.Message, StringComparison.Ordinal)`; `Assert.Contains("maior que 10 MB", ex.Message, StringComparison.Ordinal)`; `Assert.Contains("mais de 15 s", ex.Message, StringComparison.Ordinal)`; `Assert.Equal(0, clipsRead)`
- **Status:** ✅ Implementada e coberta

## Cobertura por CA (Valida)

### CA-70 — Pacote perigoso é recusado

- **Teste:** `tests/RaceSpotter.Runtime.Tests/PackLoadingTests.cs:16` (`CA_70_pacote_hostil_e_recusado_e_os_outros_carregam`), `:40` (log) e `CA_70_*` em `tests/RaceSpotter.Audio.Tests/VoicePackSecurityTests.cs`
- **Evidência:** `tests/RaceSpotter.Runtime.Tests/PackLoadingTests.cs:30`, `:53`; `tests/RaceSpotter.Audio.Tests/VoicePackSecurityTests.cs:29`, `:73`, `:229`
- **Asserção:** `Assert.Equal("valido", pack.Manifest.Id)`; `Assert.Contains("Caminho inválido", line, StringComparison.Ordinal)`; `Assert.Contains("maior que 10 MB", ex.Message, StringComparison.Ordinal)`; `Assert.Contains("mais de 15 s", ex.Message, StringComparison.Ordinal)`
- **Status:** ✅ Coberto (as quatro linhas do esquema, o log e os outros pacotes carregando)

---|---|---|
| `..\..\outro.opus` | `tests/RaceSpotter.Audio.Tests/VoicePackSecurityTests.cs:29`; `tests/RaceSpotter.Runtime.Tests/PackLoadingTests.cs:30` `Assert.Equal("valido", pack.Manifest.Id)` | ✅ |
| `C:\a.opus` | as mesmas | ✅ |
| acima de 10 MB | `tests/RaceSpotter.Audio.Tests/VoicePackSecurityTests.cs:73` `Assert.Contains("maior que 10 MB", ...)` | ✅ |
| clipe de 16 s | `tests/RaceSpotter.Audio.Tests/VoicePackSecurityTests.cs:229` `Assert.Contains("mais de 15 s", ...)` | ✅ |
| motivo no log | `tests/RaceSpotter.Runtime.Tests/PackLoadingTests.cs:53` `Assert.Contains("Caminho inválido", line, ...)` | ✅ |
| outros carregam | `tests/RaceSpotter.Runtime.Tests/PackLoadingTests.cs:30` | ✅ |

---

## Sensor de discriminação

**Não rodou.** O Controle de Aplicativo do Windows bloqueia a execução das DLLs de teste nesta máquina (0x800711C7), e o verificador não pode publicar branches mutadas. A suíte está verde na CI (run 48196279854). Litmus por leitura: 17 mutações avaliadas; sobrevivem só `>` → `>=` em `src/RaceSpotter.Audio/Packs/VoicePack.cs:44` e `:67` (R-02) e a remoção de `UnauthorizedAccessException` em `src/RaceSpotter.Runtime/SpotterService.cs:260` (R-03). Trocar `ReadBounded` por `CopyTo` é equivalente sob a BCL atual, que corta no tamanho declarado.

---

## Verificação da decisão arquitetural

### ADR-010 — Carregamento defensivo
- **Conformidade:** ⚠️ conforme, exceto o momento da checagem do tamanho declarado (R-01).

---

## Round anterior

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (round 1) | ✅ Resolvido | Teste direto da leitura limitada; zip forjado registra o corte da BCL |
| R-02 (round 1) | ✅ Resolvido | Teste de 200 MB |
| R-03 (round 1) | ✅ Resolvido | 10 MB na pasta testado; contenção documentada como defesa em profundidade |
| R-04 (round 1) | ✅ Resolvido | Motivo conferido no log |
| R-05 (round 1) | ✅ Resolvido | Caminhos validados antes do laço; divergência análoga no tamanho → R-01 deste round |
| R-06 (round 1) | ⚠️ Persiste em parte | Caminho vazio coberto; fronteira de 10 MB → R-02 deste round |
| R-07 (round 1) | ✅ Resolvido | Registrado como questão em aberto no PRD-003 |
| R-08 (round 1) | ✅ Resolvido | `ForLog` testado |
| R-09 (round 1) | ⚠️ Persiste em parte | Oficiais cobertos; `UnauthorizedAccessException` → R-03 deste round |

---

## Notas ao processo

- A T-01 foi marcada `Concluído` antes desta review; sem Bloqueante, o status se sustenta.
