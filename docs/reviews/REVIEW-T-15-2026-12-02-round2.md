# Review: T-15 — Benchmark de leitura por jogo (round 2)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md`
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-02
> **Round:** 2
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O commit `c5ee452` resolve os três findings do round 1, sem mudar o código de produção:
- a guarda agora confere o arquivo do benchmark (`AllocationGuardTests.cs:49-60`), e o README descreve exatamente o que ela verifica;
- cada caso de `Read_nao_aloca_memoria` prova o caminho que percorreu, com asserções sobre `IsAwaitingSession`, `IsLayoutIncompatible`, o evento da trava e o `Busy` (`LmuReadAllocationTests.cs:115-118`);
- os caminhos "trava ocupada" e "jogo esperando a trava" entram na medição (`:62-63`).

A CI ficou verde (167/167, run 46900047802, contra 164 no round 1; os três testes a mais são os dois casos novos e o teste do benchmark). Fica uma sugestão: o ramo que conta frames implausíveis antes de declarar o layout incompatível só roda no aquecimento, fora da janela medida (R-01).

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
| Regras implementadas (RN) | RN-34 | RN-34 no `Read` (6 caminhos) e no `Map` do LMU | ✅ |
| Cenários validados (CA) | CA-31 | Fatia de 0 B por frame (RN-34); latência, CPU e memória ficam para a T-29 | ⚠️ parcial, por desenho do plano |
| Decisões base (ADR) | ADR-002 | Respeitada; a tarefa só adiciona testes | ✅ |
| Critérios de aceite da tarefa | 1 | 1 atendido | ✅ |
| Testes prometidos | 2 (`Read_nao_aloca_memoria` por adaptador; `LmuMapperBenchmarks`) | 2, e a guarda confere o benchmark | ✅ |

---

## Contexto da implementação

### Stack detectada

- C# / .NET 10, com NativeAOT no app
- Testes em xUnit v3 sobre Microsoft.Testing.Platform; benchmarks com BenchmarkDotNet
- CI em `windows-latest`, Release (`.github/workflows/ci.yml`)
- **Fonte:** `*.csproj`, `Directory.Packages.props`, `global.json` e `.github/workflows/ci.yml`

### Padrões específicos aplicados (lidos do projeto)

> ⚠️ O repositório **não tem `CLAUDE.md`** (lacuna). Os padrões abaixo foram observados no código e nos artefatos, mas não estão declarados. O piso de segurança foi aplicado, sem achados.

- Caminho crítico sem alocação (ADR-002), com testes no padrão `*_nao_aloca_memoria`.
- Os testes de cenário se chamam `CA_XX_*`.
- Commits em Conventional Commits pt-BR, com trailer `Refs:`.

### Escopo do diff

- **Arquivos modificados:** 6 contra a `main` (2 testes novos, 3 de documentação e o relatório do round 1). O round 2 (`c5ee452`) toca 4: os dois testes, o `README.md` e o `docs/telemetry/lmu.md`.
- **Linhas adicionadas/removidas:** o round 2 sozinho tem +69 / -12.
- **Commits:** 4 (`ed3e47d`, `5af4e8b`, `b11a442`, `c5ee452`). O `check_commit` deu 0 erro e 0 aviso em `c5ee452`, que traz `Refs: T-15, CA-31`.

---

## Findings detalhados

### 🔴 Bloqueantes

Nenhum.

### 🟡 Importantes

Nenhum.

### 🟢 Sugestões

#### R-01 — O ramo de contagem de frames implausíveis roda só no aquecimento, fora da janela medida

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-34, RN-23, ADR-002
- **Evidência:** `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:180-183` (`if (++_implausibleFrames < ImplausibleFramesLimit) return ReadResult.NoNewData;`); o aquecimento do caso "layout incompativel" percorre esse ramo antes de a medição começar (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuReadAllocationTests.cs:91-95`, com a medição a partir de `:104`)
- **Descrição:** no caso "layout incompativel", as 9 primeiras leituras passam pelo ramo que conta frames implausíveis e devolvem `NoNewData`. Todas ficam no aquecimento. As 500 leituras medidas já caem no ramo de `LayoutMismatch` (`:185-186`). Com dados implausíveis intermitentes (uma leitura rasgada a cada poucos frames, que zera o contador em `:189`), o ramo de contagem roda por frame em sessão real, e nenhum caso o mede. Pela leitura, ele não aloca (só um incremento de `int`). O `lmu.md:44` lista os caminhos medidos e não nomeia esse ramo, então a documentação não erra; a lacuna é só de medição.
- **Sugestão de correção:** no caso "layout incompativel", medir também o aquecimento. Uma forma é acumular `allocated` desde a primeira leitura e conferir `NoNewData` nas `ImplausibleFramesLimit - 1` primeiras e `LayoutMismatch` daí em diante. Outra é um sétimo caso, "frame implausível isolado", que alterna um frame implausível e um válido.

---

## Cobertura por RN (Implementa)

### RN-34 — Nenhuma alocação de memória por frame no caminho entre a leitura da telemetria e o disparo do aviso, e nenhuma pausa de GC acima de 1 ms causada por ele (ADR-002).

- **Como foi implementada:** a tarefa não muda produção. Ela prova por teste que o `Read` do LMU (`LmuTelemetrySource.cs:160-212`) e o `Unlock` (`:279-286`) não alocam com 64 carros, em seis caminhos por frame: frame novo, repetido, menu, layout incompatível, trava ocupada e jogo esperando a trava. Cada caso confere também que passou pelo caminho declarado. A guarda por reflexão obriga cada adaptador a se registrar e a ter um arquivo de benchmark com `[Benchmark]`.
- **Evidência:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuReadAllocationTests.cs:104-118`; `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuMapperTests.cs:127`; `tests/RaceSpotter.Telemetry.Tests/AllocationGuardTests.cs:31-34` e `:53-59`
- **Asserção:** `Assert.Equal(0, allocated);` sobre 500 leituras medidas uma a uma (`LmuReadAllocationTests.cs:112`); para provar o caminho, `Assert.Equal(caminho == "menu", source.IsAwaitingSession);` (`:115`), `Assert.Equal(caminho == "layout incompativel", source.IsLayoutIncompatible);` (`:116`), `Assert.Equal(caminho == "jogo esperando a trava", lockEvent.WaitOne(0));` (`:117`) e `Assert.Equal(caminho == "trava ocupada" ? 1 : 0, _lock->Busy);` (`:118`); `Assert.Equal(Cars, _frame.CarCount);` nos casos com frame novo (`:121`); `Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);` no `Map` (`LmuMapperTests.cs:127`); `Assert.True(File.Exists(file), ...)` e `Assert.Contains("[Benchmark]", File.ReadAllText(file), StringComparison.Ordinal);` para o benchmark de cada adaptador (`AllocationGuardTests.cs:56` e `:58`)
- **Status:** ✅ Implementada para o `Read` e o `Map` do LMU, com a ressalva de R-01. A parte "nenhuma pausa de GC acima de 1 ms" não é medida nesta tarefa e fica com a T-29.

---

## Cobertura por CA (Valida)

### CA-31 — Metas de desempenho

- **Teste:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuReadAllocationTests.cs:64`; `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuMapperTests.cs:110`; `tests/RaceSpotter.Core.Tests/Spotter/SpotterEngineTests.cs:207` (T-07); `tests/RaceSpotter.Telemetry.Tests/AllocationGuardTests.cs:24`, `:38` e `:49`
- **Evidência:** `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuReadAllocationTests.cs:112`
- **Asserção:** `Assert.Equal(0, allocated);` (`LmuReadAllocationTests.cs:112`) em cada um dos seis caminhos; `Assert.Equal(0, allocated);` no `engine.Update` (`SpotterEngineTests.cs:248`); `Assert.Contains(source.GetType(), Covered.Keys);` para cada jogo suportado (`AllocationGuardTests.cs:44`)
- **Cobre o cenário Gherkin completo?** Não, e por desenho do plano. Cada parte do cenário:
  - **Então aloca 0 B por frame (RN-34):** coberto no `Read` e no `Map` do LMU (esta tarefa) e no `Update` do motor (T-07).
  - **E p99 ≤ 30 ms (RN-30):** fora do escopo; fica com a T-29, pendente (`PLAN-001:870-878`).
  - **E CPU < 1% e memória < 150 MB (RN-32, RN-33):** fora do escopo; também fica com a T-29.
- **Status:** ⚠️ Parcial: a fatia da RN-34 que cabe à T-15 está coberta; o restante do cenário é da T-29.

---

## Sensor de discriminação

**Profundidade:** padrão (1-3 mutações por alvo). A RN-34 não envolve dinheiro, autenticação nem integridade de dados.
**Isolamento:** não aplicado, porque nenhum mutante foi executado.
**Resultado:** não executado. A tabela abaixo é **análise estática**, não execução.

**Por que não rodou:** o Controle de Aplicativo do Windows continua bloqueando o carregamento das DLLs de teste nesta máquina (0x800711C7). A política não foi alterada nem contornada. Rodar os mutantes na CI exigiria push de branches de mutação, e o verificador não tem essa autorização. A linha de base verde existe só na CI (run 46900047802, `windows-latest`, Release, 167/167). O `git status --porcelain` da worktree real ficou vazio no começo e no fim da review.

Análise: o que cada mutação mudaria e qual asserção a pegaria. As linhas de teste referem-se à versão de `c5ee452`.

| # | Arquivo:linha | Mutação analisada | Resultado esperado (análise) |
|---|---|---|---|
| A1 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:204-206` | Alocação no caminho de frame novo | Morreria: `LmuReadAllocationTests.cs:112`, casos "frame novo" e "jogo esperando a trava" |
| A2 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:193-196` | Alocação dentro do ramo do menu | Morreria: `:112`, caso "menu" |
| A3 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:185-186` | Alocação ao declarar o layout incompatível | Morreria: `:112`, caso "layout incompativel" |
| A4 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:199-202` | Alocação no ramo de frame repetido | Morreria: `:112`, caso "frame repetido" |
| A5 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:192-196` | Ramo do menu removido (o round 1 mostrou que o caso "menu" não pegava) | Morreria agora: `Assert.Equal(caminho == "menu", source.IsAwaitingSession)` em `:115` |
| A6 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuMapper.cs:68-78` | Alocação por carro no `Map` | Morreria: `LmuMapperTests.cs:127` e `LmuReadAllocationTests.cs:112` |
| A7 | `tests/RaceSpotter.Telemetry.Tests/AllocationGuardTests.cs:17-20` | Adaptador novo sem entrada em `Covered` | Morreria: `AllocationGuardTests.cs:32-34` e `:44` |
| A8 | `tests/RaceSpotter.Telemetry.Tests/AllocationGuardTests.cs:20` | Benchmark registrado com nome inexistente (o round 1 mostrou que a guarda não pegava) | Morreria agora: `Assert.True(File.Exists(file), ...)` em `AllocationGuardTests.cs:56` |
| A9 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:263-277` | `TryLock` devolve `true` sem conferir `Busy` | Morreria: o `Unlock` zeraria o `Busy`, e `Assert.Equal(caminho == "trava ocupada" ? 1 : 0, _lock->Busy)` falha em `:118` |
| A10 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:282-285` | `Unlock` sem o `_lockEvent?.Set()` | Morreria: `Assert.Equal(caminho == "jogo esperando a trava", lockEvent.WaitOne(0))` em `:117` |
| A11 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:168-171` | Alocação no ramo de trava ocupada | Morreria: `:112`, caso "trava ocupada" |
| A12 | `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:180-183` | Alocação no ramo de contagem de frames implausíveis | Passaria: o ramo só roda no aquecimento, fora da medição (ver R-01) |

A análise de A12 deu origem a R-01. Como nenhum mutante foi executado, nenhum conta como sobrevivente pela regra do sensor, e o finding fica com a severidade dada pela leitura: o ramo é um incremento de `int` e não tem candidato plausível a alocação. Quando o ambiente permitir, vale executar A5, A8, A9, A10 e A12 para confirmar.

---

## Verificação da Decisão Arquitetural

### ADR-002 — Pipeline em tempo real com threads dedicadas e zero alocação

- **Decisão original:** no caminho crítico, nada de alocação por frame (`struct`, `Span<T>`, arrays pré-alocados, sem LINQ, closures, `string` ou `async`). O 0 B é garantido por teste na CI.
- **Implementação:** a garantia de teste do `engine.Update` (T-07) passa a valer também para o `Read` do adaptador, incluindo a trava compartilhada (`tests/RaceSpotter.Telemetry.Tests/Lmu/LmuReadAllocationTests.cs:104-118`). O LINQ, as closures e a leitura de arquivo em `AllocationGuardTests.cs:26-60` ficam em código de teste, fora do caminho crítico. O `Read` medido (`src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:160-212`) segue as regras do ADR.
- **Conformidade:** ✅ Respeitada. A exceção registrada de cerca de 96 B por procura de evento (`LmuTelemetrySource.cs:145-146`) fica no `WaitForData`, fora do `Read`, e não é tocada por esta tarefa.

---

## Notas ao processo (não-findings)

- **Dependência da árvore de fontes:** `CA_31_benchmark_de_cada_adaptador_existe` sobe do `AppContext.BaseDirectory` até achar o `RaceSpotter.slnx` (`AllocationGuardTests.cs:63-74`). Funciona na CI e localmente. Se um dia os testes rodarem a partir de um artefato copiado para fora do repositório, o teste falha com `DirectoryNotFoundException`, ou seja, de forma ruidosa e não silenciosa. Não é finding.
- **Plano e PRD:** o CA-31 continua dividido entre T-07, T-15 e T-29. Vale anotar no plano qual "Então" cabe a cada tarefa, para que a matriz não marque o CA-31 como coberto antes da T-29.
- **Padrão emergente:** registro de adaptadores com guarda por reflexão e conferência do benchmark (`AllocationGuardTests`). Sem `CLAUDE.md` no repositório, esse padrão e o `*_nao_aloca_memoria` não estão declarados; vale documentá-los.

---

## Round anterior

Comparação com `REVIEW-T-15-2026-12-02.md`, quanto ao que foi resolvido e ao que persiste. A numeração recomeçou neste relatório: os `R-XX` da coluna abaixo são do round anterior e não têm relação com os de mesmo número deste round.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round 1): a guarda não conferia o benchmark, e o README dizia que conferia | ✅ Resolvido | `CA_31_benchmark_de_cada_adaptador_existe` confere o arquivo, a classe e o `[Benchmark]` (`AllocationGuardTests.cs:49-60`). O README agora descreve exatamente essa verificação (`README.md:132`). |
| R-02 (round 1): os casos "menu" e "frame repetido" não provavam o caminho | ✅ Resolvido | As asserções de `:115-118` amarram cada caso ao seu ramo. A remoção do ramo do menu agora seria pega em `:115` (A5). |
| R-03 (round 1): os caminhos de trava ocupada não eram medidos | ✅ Resolvido | Os casos "trava ocupada" e "jogo esperando a trava" (`:62-63`) medem os dois caminhos e provam que passaram por eles (`:117-118`). O `lmu.md:44` lista os seis caminhos medidos. |

---

## Conclusão

O round 2 fecha os três findings do round 1 com testes que, pela análise, discriminam o caminho e não só o resultado: um `TryLock` que ignorasse a trava ou um `Unlock` que esquecesse o evento seriam pegos, além de qualquer alocação nos seis caminhos medidos. A guarda deixou de ser só um registro e passou a conferir o benchmark. Resta uma sugestão de baixo risco sobre o ramo de contagem de frames implausíveis (R-01), que pode entrar agora ou com o segundo adaptador.

**Próximos passos sugeridos:**

- Considerar R-01 nesta tarefa (medir o aquecimento do caso "layout incompativel") ou registrar o adiamento.
- Executar o sensor de discriminação (A5, A8, A9, A10 e A12) quando o ambiente local voltar a carregar as DLLs de teste ou houver autorização para rodar os mutantes na CI.
