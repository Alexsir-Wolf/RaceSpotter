# Review: T-25 — Fatia de perfis de configuração por jogo

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** PRD-001 (RN-10, RN-26, CA-29, recebidos no payload da review)
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-006; ADR-002 consultado por tocar a thread de telemetria)
> **SPEC-UI de referência:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md` (UI-04)
> **Reviewer:** Claude (skill de review SDD v1.0)
> **Data:** 2026-12-02
> **Round:** 2
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O commit `dadf796` endereça os quatro Importantes e a Sugestão R-07 do round 1. O pump passa o jogo no aviso de conexão, e o serviço aplica o perfil por esse caminho, agora coberto por teste. Opções do motor, chaves e tabela de frases são aplicadas sob um lock único (`ApplyProfile`). As frases por perfil ganharam teste que discrimina, o teste de isolamento entre perfis parte do estado certo e a ADR-006 foi corrigida. CI verde (run 46954404127: 211 testes, 0 falhas). Não sobra Importante nem Bloqueante. Ficam três Sugestões: as duas de UI do round 1, que não foram tocadas, e uma lacuna residual nova, de menor alcance: a ligação entre a chave e o pacote de voz não é testada, porque os testes de serviço rodam sem pacotes.

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 0 |
| Importante | 0 |
| Sugestão   | 3 |
| **Total**  | **3** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras implementadas (RN) | RN-26, RN-10 | RN-26, RN-10 | ✅ |
| Cenários validados (CA) | CA-29 | CA-29 pelo caminho de conexão real do serviço | ✅ |
| Decisões base (ADR) | ADR-006 | ADR-006 respeitada | ✅ |
| Critérios de aceite da tarefa | 2 | 2 atendidos | ✅ |
| Telas e estados (UI) | UI-04 (perfil) | `.perfil`, com `.default` e `.restaurado` preservados | ✅ |
| Testes prometidos | migração do Format 1 + escolha do perfil por jogo | ambos | ✅ |
| Porta de mão única | formato do `settings.json`, migração da 0.1.0 | entregue e testada; sem mudança neste round | ✅ |

---

## Contexto da implementação

### Stack detectada

- C# / .NET 10 com NativeAOT
- UI: Avalonia 12, árvore visual em código (sem XAML)
- Persistência: `settings.json` com System.Text.Json source-gen
- Testes: xUnit v3
- **Fonte:** `*.csproj`, `Directory.Packages.props`, `global.json`, `.github/workflows/ci.yml` (payload) e ADR-006

### Padrões específicos aplicados (lidos do projeto)

- Testes de cenário nomeados `CA_XX_descricao`
- Caminho crítico sem alocação (ADR-002)
- Textos da UI via `UiText`, com paridade pt-BR/en testada (`tests/RaceSpotter.Runtime.Tests/RuntimeTests.cs:129`)
- Commits Conventional Commits em pt-BR com trailer `Refs:`

> ⚠️ O projeto não tem `CLAUDE.md`. Os padrões acima vieram do payload e da inspeção do repositório. Fora deles, só o piso de segurança foi aplicado, sem achados.

### Escopo do diff

- **Round 2 (`git diff HEAD~1`):** 5 arquivos, +102 / -29 (`SpotterService.cs`, `TelemetryPump.cs`, `SpotterProfileTests.cs`, `TelemetryPumpTests.cs`, `proposta-arquitetural.md`)
- **Tarefa inteira (`main...HEAD`):** 14 arquivos, +804 / -71, incluindo o relatório do round 1
- **Commits:** 4 (`4f00a55`, `87d1cda`, `76d8625`, `dadf796`). `check_commit` de `dadf796`: 0 erro e 0 aviso, com trailer `Refs: T-25, CA-29`

---

## Findings detalhados

### 🔴 Bloqueantes

Nenhum.

### 🟡 Importantes

Nenhum.

### 🟢 Sugestões

#### R-01 — O seletor oferece perfis de jogos ainda "em breve" (persiste do round 1)

- **Eixo:** 6. Conformidade de interface
- **Referência cruzada:** UI-04.perfil
- **Evidência:** `src/RaceSpotter.App/Pages/SettingsPages.cs:58`
- **Descrição:** `ProfileGames` lista LMU, AMS2, ACC e iRacing, mas a página Jogos marca os três últimos como indisponíveis (`SettingsPages.cs:39-42`). Isso está de acordo com a SPEC-UI atualizada, mas o usuário pode ajustar um perfil que ainda não tem efeito.
- **Sugestão de correção:** marcar "(em breve)" no item, ou mostrar uma dica quando o jogo escolhido não estiver disponível.

#### R-02 — Indicação "Este é o jogo conectado" não acompanha a conexão com a página aberta (persiste do round 1)

- **Eixo:** 6. Conformidade de interface
- **Referência cruzada:** UI-04.perfil
- **Evidência:** `src/RaceSpotter.App/Pages/SettingsPages.cs:82`
- **Descrição:** a dica é escolhida quando a página é montada. Se o jogo conecta ou desconecta com a página Spotter aberta, ela fica desatualizada até a página ser remontada.
- **Sugestão de correção:** atualizar o texto no `_refresh` de 250 ms da janela, ou remontar a página quando `ActiveProfileGame` mudar.

#### R-03 — A ligação da chave do perfil com a frase do pacote não tem teste

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-26
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:299`
- **Descrição:** `ApplyProfile` calcula `_keyByCall` pelo perfil (`SpotterService.cs:274`), e o teste novo afirma sobre essas chaves via `PhraseKeyFor` (`tests/RaceSpotter.Runtime.Tests/SpotterProfileTests.cs:275-289`). A segunda metade não tem teste: `RebuildPhrases` lê `_keyByCall` para preencher `_phraseByCall`, a frase que `Speak` toca. Os testes de serviço rodam sem pacote carregado, e nessa situação `RebuildPhrases` sai na linha 288 (`packs.Count == 0`). Busca: `grep -rn "_phraseByCall\|Packs =\|LoadPacks" tests` não encontra nada. Se alguém voltar a calcular a chave pelos campos da raiz dentro de `RebuildPhrases`, a suíte continua verde.
- **Por que é Sugestão:** a parte da tarefa que muda o comportamento (a chave por perfil) está provada, e a busca da chave no pacote já existia antes da T-25. O risco que sobra é uma regressão futura nessa ligação.
- **Sugestão de correção:** um teste com um `VoicePack` mínimo em memória, conferindo `_phraseByCall` (ou um `PhraseFor(call)` interno) depois de `SetActiveGame`.

---

## Cobertura por RN (Implementa)

### RN-26 — O usuário pode ter perfis de configuração por jogo

- **Como foi implementada:** `SpotterProfile` (`src/RaceSpotter.Runtime/SpotterProfile.cs:11-21`). Perfis por jogo em `AppSettings` (`src/RaceSpotter.Runtime/AppSettings.cs:50-53`), com `ProfileFor`/`WithProfile` (`src/RaceSpotter.Runtime/AppSettings.cs:85-119`). Aplicação atômica do perfil ativo no motor e nas frases (`src/RaceSpotter.Runtime/SpotterService.cs:265-279`), disparada pela conexão (`src/RaceSpotter.Runtime/SpotterService.cs:364-367`). Edição por jogo na página Spotter (`src/RaceSpotter.App/Pages/SettingsPages.cs:66-123`).
- **Evidência:** `tests/RaceSpotter.Runtime.Tests/SpotterProfileTests.cs:278` e `tests/RaceSpotter.Runtime.Tests/SpotterProfileTests.cs:261`
- **Asserção:** `service.SetActiveGame(GameId.LeMansUltimate); Assert.Equal(oval, service.PhraseKeyFor(SpotterCall.CarLeft));` (a raiz tem `OvalMode = false` e o perfil do LMU tem `true`), e `service.Apply(withLmu.WithProfile(GameId.IRacing, new SpotterProfile { CarLength = 4.1 })); Assert.Equal(5.3f, service.EngineOptions.CarLength, 0.001f);`
- **Status:** ✅ Implementada (lacuna residual da ligação com o pacote em R-03)

### RN-10 — Dimensões do carro vêm do jogo quando ele informa; senão, das configurações (4,5 × 1,8 m)

- **Como foi implementada:** as dimensões de fallback saem do perfil do jogo (`src/RaceSpotter.Runtime/SpotterProfile.cs:24-33`), aplicadas no motor em `src/RaceSpotter.Runtime/SpotterService.cs:271`. O padrão continua 4,5 × 1,8 (`src/RaceSpotter.Runtime/SpotterProfile.cs:20-21`).
- **Evidência:** `tests/RaceSpotter.Runtime.Tests/SpotterProfileTests.cs:55-58`
- **Asserção:** `Assert.Equal(5f, lmu.CarLength); Assert.Equal(2f, lmu.CarWidth); Assert.Equal(4.6f, acc.CarLength); Assert.Equal(1.9f, acc.CarWidth);`
- **Status:** ✅ Implementada

---

## Cobertura por CA (Valida)

### CA-29 — Perfil por jogo

- **Teste:** `tests/RaceSpotter.Runtime.Tests/SpotterProfileTests.cs:211-234` (serviço), `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:236-242` (o pump informa o jogo)
- **Evidência:** `tests/RaceSpotter.Runtime.Tests/SpotterProfileTests.cs:221-231`
- **Asserção:** `service.OnConnectionChanged(true, GameId.LeMansUltimate); Assert.Equal(5f, service.EngineOptions.CarLength);`, depois `service.OnConnectionChanged(true, GameId.AssettoCorsaCompetizione); Assert.Equal(4.6f, service.EngineOptions.CarLength);`. A ponta do pump tem `Assert.Equal([(true, GameId.LeMansUltimate), (false, GameId.None)], _connectionChanges);` (`TelemetryPumpTests.cs:242`)
- **Cobre o cenário Gherkin completo?** Sim. O Dado (LMU 5 m, ACC 4,6 m) é o arranjo das linhas 213-215. O Quando ("conecto em cada jogo") é o mesmo handler que o loop de telemetria registra (`SpotterService.cs:315`), e o teste do pump prova que o jogo conectado chega nele. O Então afirma sobre o estado do motor, não sobre uma chamada. Ficou sem teste só a amarração `TelemetryPump(..., OnConnectionChanged)` dentro de `TelemetryLoop`, que é uma linha checada pelo compilador.
- **Status:** ✅ Coberto

---

## Sensor de discriminação

**Profundidade:** padrão (1-3), estendida para 6 mutações por leitura sobre o código novo do round
**Isolamento:** não aplicado — nenhuma mutação foi executada
**Resultado:** não executado

O sensor **não rodou**. O Controle de Aplicativo do Windows bloqueia as DLLs de teste localmente (a política não foi alterada), e não há autorização de push para rodar mutantes na CI. A pré-condição existe: a suíte está verde na CI (run 46954404127, 211/211). `git status --porcelain` estava vazio no início e continua vazio no fim.

Abaixo, a **análise estática marcada**, refeita contra o código novo. É uma previsão por leitura, não resultado de execução: não conta como mutante morto nem sobrevivente. Os itens 5 e 6 do round 1 viraram 1 a 5:

| # | Arquivo:linha | Mutação considerada | Previsão por leitura |
|---|---|---|---|
| 1 | `src/RaceSpotter.Runtime/SpotterService.cs:367` | `connected ? game : GameId.None` → `GameId.None` (mutante 5 do round 1, na forma nova) | Morreria: `SpotterProfileTests.cs:222` espera `5f` |
| 2 | `src/RaceSpotter.Runtime/SpotterService.cs:367` | `connected ? game : GameId.None` → `game` | Morreria: `SpotterProfileTests.cs:245` espera `GameId.None` |
| 3 | `src/RaceSpotter.Runtime/TelemetryPump.cs:112` | `Invoke(true, _game)` → `Invoke(true, GameId.None)` | Morreria: `TelemetryPumpTests.cs:242` |
| 4 | `src/RaceSpotter.Runtime/SpotterService.cs:274` | `profile.OvalMode` → `settings.OvalMode` (mutante 6 do round 1) | Morreria: `SpotterProfileTests.cs:278` |
| 5 | `src/RaceSpotter.Runtime/SpotterService.cs:274` | `profile.ThreeWideCalls` → `true` | Morreria: `Assert.NotEqual` em `SpotterProfileTests.cs:284-286` |
| 6 | `src/RaceSpotter.Runtime/SpotterService.cs:299` | `_keyByCall[(int)call]` → chave recalculada pelos campos da raiz | Previsto passar (sem pacote, o código não é alcançado) → R-03 |

O item 6 é a lacuna de R-03. Se uma execução confirmar o sobrevivente, R-03 sobe para Bloqueante pela regra do sensor. A remoção do lock não foi listada porque a corrida não é reproduzível de forma determinística por teste unitário. A correção foi conferida por leitura (ver ADR-002 abaixo).

---

## Cobertura por UI (Telas)

### UI-04 — Spotter

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.perfil` | Sim (tarefa) | ✅ | `src/RaceSpotter.App/Pages/SettingsPages.cs:70-82` e `:123`; `src/RaceSpotter.App/SettingsWindow.cs:37`; `src/RaceSpotter.App/SettingsWindow.cs:137-141` |
| `.restaurado` | Sim (preservado) | ✅ | `src/RaceSpotter.App/Pages/SettingsPages.cs:109-111` |
| `.default` | Sim (preservado) | ✅ | `src/RaceSpotter.App/Pages/SettingsPages.cs:66-102` |

Este round não mexeu na UI. O que foi observado no round 1 continua valendo: textos em pt-BR e en com paridade, `ComboBox` sem binding por reflexão, e uma mudança na SPEC-UI dentro do que ela já permitia. As Sugestões R-01 e R-02 seguem abertas.

---

## Verificação da Decisão Arquitetural

### ADR-006 — Interface Avalonia montada em código, tray primeiro

- **Decisão original:** UI em C# sem XAML e sem binding por reflexão. Configurações em `%APPDATA%\RaceSpotter\settings.json`, com JSON source-gen e gravação atômica. Textos em pt-BR e en.
- **Implementação:** `SpotterProfile` está no contexto source-gen (`src/RaceSpotter.Runtime/AppSettings.cs:186`). Os perfis são propriedades tipadas (`src/RaceSpotter.Runtime/AppSettings.cs:50-53`). A ADR descreve o formato 2, e a frase emendada foi corrigida (`docs/architecture/proposta-arquitetural.md:217`). O build Release AOT passou na CI.
- **Conformidade:** ✅ Respeitada

### ADR-002 — Pipeline em tempo real (consultado, não listado em Decisões base)

- **Implementação:** `ApplyProfile` (`src/RaceSpotter.Runtime/SpotterService.cs:265-279`) lê `_settings` e `_activeGame` dentro do `_profileLock` e, ali mesmo, grava `_engine.Options`, `_keyByCall` e `_phraseByCall`. `Apply` e `SetActiveGame` gravam o campo que lhes cabe antes de entrar no lock. Quem entra por último vê as duas gravações, então a intercalação do round 1 deixa de produzir opções velhas. O lock só é pego por `Apply` (UI), pela conexão (telemetria) e por `LoadPacks`, nunca no laço por frame: `Update` e `Speak` não o tocam. A alocação de `RebuildPhrases` continua uma vez por conexão.
- **Conformidade:** ✅ Respeitada

---

## Notas ao processo (não-findings)

- **Correção de fato do round 1:** R-01 (round anterior) dizia que `TelemetryPumpTests.cs` "não registra o callback". Estava errado. O teste já registrava `_connectionChanges.Add` e afirmava `[true, false]` em `Avisa_a_conexao_e_a_desconexao`. A busca usou `onConnectionChanged`, que não pega `_connectionChanges`. A substância do finding valia: o caminho do serviço não tinha teste. Mas a frase sobre o pump era um falso negativo e fica registrada aqui.
- **Downgrade da porta de mão única:** sem mudança. Se o usuário voltar à 0.1.0, a primeira gravação descarta os perfis. Vale uma linha nas notas da release.
- **Nome de teste:** `CA_29_arquivo_da_0_1_0_e_migrado_sem_perder_nada` continua com o prefixo do CA para um critério de aceite da tarefa.
- **Contexto do agente:** o projeto ainda não tem `CLAUDE.md`. Vale gerar um com a skill de contexto do pipeline.

---

## Round anterior

Comparação com `docs/reviews/REVIEW-T-25-2026-12-02.md`. A numeração recomeçou neste relatório: os `R-XX` abaixo são do round anterior e não têm relação com os de mesmo número deste round.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round anterior) — Gatilho "ao conectar" do CA-29 sem teste | ✅ Resolvido | O pump passa o jogo (`TelemetryPump.cs:112`), o handler do serviço virou `internal` com o jogo como parâmetro (`SpotterService.cs:364-367`) e foi testado (`SpotterProfileTests.cs:221-246`, `TelemetryPumpTests.cs:242`) |
| R-02 (round anterior) — Corrida entre `Apply` e `SetActiveGame` | ✅ Resolvido | Lock único em `ApplyProfile` (`SpotterService.cs:265-279`), conferido por leitura |
| R-03 (round anterior) — Frases do perfil sem teste | ✅ Resolvido | Chaves por perfil testadas (`SpotterProfileTests.cs:265-289`). A ligação com o pacote, mais estreita, ficou como R-03 deste round |
| R-04 (round anterior) — Asserção do isolamento entre perfis verificava o fallback | ✅ Resolvido | Parte de `withLmu` e afirma `5.3f` (`SpotterProfileTests.cs:256-261`) |
| R-05 (round anterior) — Seletor com jogos "em breve" | ⚠️ Persiste | Ver R-01 deste round |
| R-06 (round anterior) — Dica do jogo conectado desatualiza | ⚠️ Persiste | Ver R-02 deste round |
| R-07 (round anterior) — Frase emendada na ADR-006 | ✅ Resolvido | `proposta-arquitetural.md:217` com o ponto |

---

## Conclusão

O round 2 fecha bem os quatro Importantes. O conserto do gatilho ficou melhor que o sugerido: passar o jogo no próprio aviso elimina a leitura de `_pump` no callback, em vez de só testá-la. O lock em `ApplyProfile` resolve a corrida sem tocar o caminho crítico. Os testes novos discriminam: por leitura, os mutantes que sobreviviam no round 1 agora morrem.

O que resta é opcional: duas melhorias de UI e um teste da ligação com o pacote de voz.

**Próximos passos sugeridos:**

- Integrar a branch. Não há Bloqueante nem Importante.
- Quando houver ambiente, rodar os mutantes 1, 4 e 6 da tabela do sensor na CI. Se o 6 sobreviver, tratar R-03 antes da release.
- Considerar R-01 e R-02 numa tarefa de polimento da UI-04, e a nota de downgrade nas notas da release.
