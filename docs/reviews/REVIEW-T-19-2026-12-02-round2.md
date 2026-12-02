# Review: T-19 — Fatia de escolha do dispositivo de saída (round 2)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md`, `docs/architecture/adrs/ADR-004-saida-de-audio-wasapi.md`
> **SPEC-UI de referência:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md`
> **Reviewer:** Claude (skill de review SDD v1.0)
> **Data:** 2026-12-02
> **Round:** 2
> **Recomendação final:** ⚠️ Aprovado com ressalvas

---

## Sumário executivo

O commit `9304bd0` corrige os dois achados técnicos do round 1. Um dispositivo conectado que não abre deixou de ser tentado a cada checagem: agora só é tentado de novo depois de sair e voltar da lista, ou de uma nova escolha (`_chosenFailed`). Quatro testes novos descrevem o caso, incluindo o que faltava no round 1 (`Check()` depois da falha). A fábrica da saída do serviço ganhou teste que prova o id repassado ao `WasapiOutput`. O teste manual com headset entrou nos pontos de validação humana do plano, seguindo o precedente da T-14. A CI da branch está verde (run 46911203567, 195/195, Release com AOT). Continua aberta a mudança de PRD e SPEC-UI feita junto com o código, que depende de decisão do usuário (R-01). Há duas sugestões que vêm do round 1 e uma nova sobre como o escolhido que falhou volta a ser tentado. Nenhum Bloqueante.

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 0 |
| Importante | 1 |
| Sugestão   | 3 |
| **Total**  | **4** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras implementadas (RN) | RN-29 (parte do dispositivo) | RN-29 | ✅ |
| Cenários validados (CA) | CA-30 | CA-30 automatizado até a fábrica do `WasapiOutput`; a saída real no headset depende da validação humana rastreada em `PLAN-001-spotter-por-voz.md:916` | ⚠️ parcial, rastreado no plano |
| Decisões base (ADR) | ADR-004, ADR-006 | ambas respeitadas | ✅ |
| Critérios de aceite da tarefa | 2 | "volta ao padrão sem travar" atendido; "sai no escolhido" atendido até a fábrica, com a ponta de hardware pendente da validação humana | ⚠️ |
| Telas e estados (UI) | UI-06 (dispositivo, dispositivoRemovido) | dispositivo, dispositivoRemovido | ✅ |
| Testes prometidos | 2 (unit com enumerador falso; manual com headset) | unit criado; roteiro manual escrito e listado no plano como validação humana pendente | ✅ |

---

## Contexto da implementação

### Stack detectada

- C# / .NET 10 com NativeAOT; COM via `[GeneratedComInterface]` (`BuiltInComInteropSupport=false`)
- UI: Avalonia 12 montada em código, sem XAML
- Testes: xUnit v3 na Microsoft.Testing.Platform
- **Fonte:** inspeção do repositório (`*.csproj`, `Directory.Packages.props`, `global.json`, `.github/workflows/ci.yml`) e proposta arquitetural (ADR-002, ADR-004, ADR-006)

### Padrões específicos aplicados (lidos do projeto)

- Testes de cenário nomeados `CA_XX_descricao` (convenção dos testes existentes)
- Caminho crítico sem alocação, com threads dedicadas (ADR-002)
- Textos da UI via `UiText`, com paridade pt-BR/en testada (`tests/RaceSpotter.Runtime.Tests/RuntimeTests.cs:129`)
- Commits Conventional Commits em pt-BR com trailer `Refs:`

> ⚠️ O projeto não tem `CLAUDE.md`. Os padrões acima foram inferidos do código, dos testes e da proposta arquitetural. Além deles, aplicou-se o piso de segurança (PII em log, segredo hardcoded), sem ocorrência no diff.

### Escopo do diff

- **Diff do round (`9304bd0`):** 6 arquivos, +118 / -2
- **Diff acumulado contra a `main`:** 22 arquivos, +1299 / -54 (inclui o relatório do round 1, `6f57ecd`)
- **Commits:** 4 (`ce3a171`, `2293102`, `6f57ecd`, `9304bd0`). `check_commit` de `9304bd0`: 0 erro e 0 aviso

---

## Findings detalhados

### 🔴 Bloqueantes

Nenhum.

### 🟡 Importantes

#### R-01 — PRD e SPEC-UI alterados para coincidir com o código, ainda sem aceite registrado

- **Eixo:** 3. Aderência ao spec
- **Referência cruzada:** RN-29, UI-06.dispositivoRemovido
- **Evidência:** `docs/prds/PRD-001-spotter-por-voz.md:128`; `docs/prototype/SPEC-UI-001-spotter-por-voz.md:238-239`
- **Descrição:** persiste o R-03 do round 1, sem mudança neste round. O desvio do PRD passou a incluir "volta ao escolhido quando ele reaparece". Na SPEC-UI, o `.dispositivoRemovido` passou a valer também quando o escolhido "não abriu", e o aviso só aparece "ao abrir a página". As três mudanças vieram junto com o código que as satisfaz, sem registro de aceite. O `9304bd0` refina mais o comportamento (o escolhido que falhou só é tentado de novo depois de sair e voltar da lista), e isso também não está no PRD.
- **Por quê é Importante:** spec reescrita na mesma tarefa que a implementa precisa de aceite explícito, senão a rastreabilidade só confirma o que o código já faz. Está com o usuário para decisão.
- **Sugestão de correção:** registrar o aceite numa nota na T-19 ou no PRD, incluindo a regra de nova tentativa do `9304bd0`. Se a decisão for outra, ajustar código e spec juntos.

### 🟢 Sugestões

#### R-02 — Escolhido que falhou sem sair da lista só volta se o usuário trocar de opção duas vezes

- **Eixo:** 5. Qualidade do código
- **Referência cruzada:** RN-29, UI-06.dispositivo
- **Evidência:** `src/RaceSpotter.Runtime/AudioOutputController.cs:86-92`; `src/RaceSpotter.App/SettingsController.cs:33`; `src/RaceSpotter.App/Pages/SettingsPages.cs:230-237`
- **Descrição:** com `_chosenFailed`, uma falha transitória num dispositivo que continua listado (ex.: headset Bluetooth listado como ativo antes de ficar pronto, ou um app que soltou o modo exclusivo) só é tentada de novo se ele sair e voltar da lista ou se houver nova escolha. Na UI não dá para escolher o mesmo item de novo: o `ComboBox` não dispara `SelectionChanged`, e o `SettingsController.Update` descarta mudança igual (`next == Current`). O usuário precisa ir para "Dispositivo padrão do Windows" e depois voltar ao headset. O teste `Dispositivo_que_falhou_e_tentado_de_novo_ao_escolher_outra_vez` (`AudioOutputControllerTests.cs:108`) chama `Open` direto e não passa por esse caminho.
- **Sugestão de correção:** tentar de novo com backoff longo (ex.: 30 s), ou mostrar uma ação "tentar de novo" junto do aviso de `.dispositivoRemovido`.

#### R-03 — Na troca de taxa, os clipes tocam na taxa antiga até os pacotes recarregarem

- **Eixo:** 5. Qualidade do código
- **Referência cruzada:** RN-29, ADR-002
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:322-335` e `:247`
- **Descrição:** persiste o R-04 do round 1, sem mudança. Ao reabrir num dispositivo com outra taxa, os bipes são refeitos na hora, mas as frases continuam na taxa antiga, com velocidade e tom alterados, até o `LoadPacks` em segundo plano terminar.
- **Sugestão de correção:** silenciar as frases até o recarregamento terminar, ou reamostrar na carga.

#### R-04 — Troca de dispositivo abre a WASAPI de forma síncrona na thread da UI

- **Eixo:** 5. Qualidade do código
- **Referência cruzada:** ADR-006
- **Evidência:** `src/RaceSpotter.Runtime/SpotterService.cs:161-167`; `src/RaceSpotter.Audio/Windows/WasapiOutput.cs:68`
- **Descrição:** persiste o R-05 do round 1, sem mudança. `Apply` → `_audio.Open` faz `Join` da thread antiga e `_ready.Wait()` sem timeout na thread da UI, que também pode esperar o `_audioLock` da checagem periódica.
- **Sugestão de correção:** despachar o `Open` para fora da UI e remontar a página quando terminar.

---

## Cobertura por RN (Implementa)

### RN-29 — O usuário pode escolher o dispositivo de saída de áudio, ajustar o volume e escolher o pacote de voz.

- **Como foi implementada:** `AppSettings.AudioDeviceId` guarda o id. `SettingsPages.OutputDevice` monta o seletor a partir de `AudioDeviceChoices.For`. `SpotterService.Apply` reabre a saída quando o id muda. O `AudioOutputController` abre no escolhido ou no padrão e não insiste num escolhido que falhou. `SpotterService.CreateOutput` cria o `WasapiOutput` com o id, e o `WasapiOutput` abre esse id por `IMMDeviceEnumerator.GetDevice`. Volume e pacote de voz já existiam antes da tarefa.
- **Evidência:** `src/RaceSpotter.Runtime/AudioOutputController.cs:112-143`; `src/RaceSpotter.Runtime/SpotterService.cs:92` e `:305`; `src/RaceSpotter.Audio/Windows/WasapiOutput.cs:137-150`; `src/RaceSpotter.App/Pages/SettingsPages.cs:214-249`
- **Asserção:** `Assert.Equal(Headset.Id, output.DeviceId);` (`tests/RaceSpotter.Runtime.Tests/AudioOutputControllerTests.cs:24`); `Assert.Equal(deviceId, wasapi.DeviceId);` (`tests/RaceSpotter.Runtime.Tests/SpotterServiceAudioTests.cs:19`); `Assert.Equal(Headset.Id, store.Load().AudioDeviceId);` (`AudioOutputControllerTests.cs:308`); `Assert.Equal(2, choices.Selected);` (`tests/RaceSpotter.Runtime.Tests/AudioDeviceChoicesTests.cs:32`)
- **Status:** ✅ Implementada

---

## Cobertura por CA (Valida)

### CA-30 — Dispositivo de saída

- **Teste:** `tests/RaceSpotter.Runtime.Tests/AudioOutputControllerTests.cs:17`, `:45`, `:60`, `:76`, `:91`, `:144`, `:300`; `tests/RaceSpotter.Runtime.Tests/SpotterServiceAudioTests.cs:14`; `tests/RaceSpotter.Runtime.Tests/AudioDeviceChoicesTests.cs:12`, `:28`; manual `docs/testes/manual.md:47-50`
- **Evidência:** `tests/RaceSpotter.Runtime.Tests/AudioOutputControllerTests.cs:24` (escolhido), `:52-54` (desconectado volta ao padrão), `:85-87` (falha sem derrubar o padrão), `:152-156` (removido em uso volta ao padrão); `tests/RaceSpotter.Runtime.Tests/SpotterServiceAudioTests.cs:19` (fábrica repassa o id)
- **Asserção:** `Assert.Equal(Headset.Id, output.DeviceId);` e `Assert.Equal(Headset.Id, controller.ActiveDeviceId);` (`AudioOutputControllerTests.cs:24-26`); `Assert.Equal(2, _outputs.Count);` com `Assert.False(_outputs[1].Disposed);` (`:85-86`); `Assert.Null(_outputs[1].DeviceId);` com `Assert.True(controller.DeviceMissing);` (`:154-156`); `Assert.Equal(deviceId, wasapi.DeviceId);` (`SpotterServiceAudioTests.cs:19`)
- **Cobre o cenário Gherkin completo?** Parcialmente. O Dado e a decisão de abrir no headset estão provados até o `WasapiOutput` receber o id. O "Então ele sai no headset" na WASAPI real (`WasapiOutput.cs:137-150`) só pode ser verificado com hardware. O roteiro 19-22 é essa verificação, e a execução dele ficou rastreada como validação humana pendente em `PLAN-001-spotter-por-voz.md:916`, como já acontece com a T-14 (`:915`). A tarefa já está `Concluído` com essa validação em aberto.
- **Status:** ⚠️ Parcialmente coberto: a parte automatizável está coberta, e a ponta de hardware está rastreada no plano (destino do R-02 do round 1)

---

## Sensor de discriminação

**Profundidade:** padrão (1-3)
**Isolamento:** não aplicado
**Resultado:** não executado

O sensor não rodou. O Controle de Aplicativo do Windows bloqueia localmente as DLLs de teste e os analisadores do Avalonia (0x800711C7), e a política não foi alterada. Sem autorização de push, também não há como rodar mutantes na CI. A suíte da branch está verde na CI (run 46911203567, 195/195, Release com AOT), então a pré-condição existe, mas a execução não aconteceu.

Como complemento, **análise estática** (não conta como resultado do sensor):

| # | Arquivo:linha | Mutação considerada | Resultado provável (análise) |
|---|---|---|---|
| 1 | `src/RaceSpotter.Runtime/AudioOutputController.cs:92` | remover `&& !_chosenFailed` | Morreria: `AudioOutputControllerTests.cs:82` espera `Check()` falso |
| 2 | `src/RaceSpotter.Runtime/AudioOutputController.cs:89` | remover o reset `_chosenFailed = false` ao sair da lista | Morreria: `AudioOutputControllerTests.cs:102` espera `Check()` verdadeiro |
| 3 | `src/RaceSpotter.Runtime/SpotterService.cs:305` | `new WasapiOutput(renderer, deviceId)` → `new WasapiOutput(renderer)` | Morreria: `SpotterServiceAudioTests.cs:19` com `"{headset}"`. Era o mutante que, no round 1, sobreviveria |
| 4 | `src/RaceSpotter.Runtime/SpotterService.cs:92` | `CreateOutput(_mixer, id)` → `CreateOutput(_mixer, null)` | Sobreviveria à suíte automatizada. Só o roteiro manual pega, e ele está rastreado em `PLAN-001-spotter-por-voz.md:916` |

---

## Cobertura por UI (Telas)

### UI-06 — Áudio e rádio

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `.dispositivo` | Sim | ✅ | `src/RaceSpotter.App/Pages/SettingsPages.cs:216-241`; `src/RaceSpotter.Runtime/AudioDeviceChoices.cs:30-49`. O padrão do Windows é a primeira opção (`AudioDeviceChoicesTests.cs:16-22`), e o escolhido desconectado aparece como "Dispositivo escolhido (desconectado)" (`UiText.cs:86`, `:174`) |
| `.dispositivoRemovido` | Sim | ✅ | `src/RaceSpotter.App/Pages/SettingsPages.cs:243-246`. Texto vermelho com a mensagem da SPEC-UI (`UiText.cs:87`, `:175`), avaliado ao montar a página (ver R-01) |

Restrições de interface: os textos novos existem em pt-BR e en, e a paridade é coberta por `Assert.Empty(UiText.MissingKeys("en"));` (`tests/RaceSpotter.Runtime.Tests/RuntimeTests.cs:129`). A UI segue em código, sem XAML. Este round não mudou nada na UI.

---

## Verificação da Decisão Arquitetural

### ADR-004 — Saída de áudio WASAPI própria com COM gerado em compilação

- **Decisão original:** WASAPI em shared mode, orientada a evento, com `[GeneratedComInterface]`, thread de render própria e mix format do dispositivo.
- **Implementação:** sem mudança de interop neste round. O `9304bd0` só expõe `WasapiOutput.DeviceId` (`WasapiOutput.cs:35`) e extrai a fábrica `SpotterService.CreateOutput` (`SpotterService.cs:305`). A nova regra de tentativa vive no `AudioOutputController` (Runtime), fora do caminho crítico, como o ADR atualizado descreve.
- **Conformidade:** ✅ Respeitada

### ADR-006 — Interface Avalonia montada em código, tray primeiro

- **Decisão original:** UI em C# sem XAML; configurações em `settings.json` com JSON source-gen; textos pt-BR/en.
- **Implementação:** sem mudança neste round. Seletor em código (`SettingsPages.cs:214-249`). `audioDeviceId` serializado, com a asserção `Assert.Contains("\"audioDeviceId\"", File.ReadAllText(path), StringComparison.Ordinal);` (`AudioOutputControllerTests.cs:309`).
- **Conformidade:** ✅ Respeitada (ressalva de responsividade em R-04)

---

## Notas ao processo (não-findings)

- **Plano:** a validação humana da T-19 está em `PLAN-001-spotter-por-voz.md:916`. Depois de executar os itens 19-22, registrar o resultado ali, como foi feito com o roteiro do LMU (`:330`).
- **PRD:** se o aceite do R-01 sair, vale incluir no desvio "Dispositivo de áudio removido" a regra de não insistir num escolhido que falhou.
- **Padrão emergente:** fábrica `internal static` exposta para teste (`CreateOutput`, com `InternalsVisibleTo`) para provar a composição sem hardware. Vale documentar quando o projeto tiver `CLAUDE.md`.

---

## Round anterior

Comparação com `REVIEW-T-19-2026-12-02.md`. A numeração recomeçou neste relatório: os `R-XX` da coluna abaixo são do round anterior e não têm relação com os de mesmo número deste round.

| Item anterior | Status | Comentário |
|---------------|--------|------------|
| R-01 (round 1) — Escolhido listado que não abre faz o padrão ser reaberto a cada 2 s | ✅ Resolvido | `_chosenFailed` em `AudioOutputController.cs:22`, `:86-92` e `:139`. Provado por `Assert.False(controller.Check());` e `Assert.Equal(2, _outputs.Count);` (`AudioOutputControllerTests.cs:82-85`). A forma de nova tentativa gerou a Sugestão R-02 deste round |
| R-02 (round 1) — `Concluído` sem registro do roteiro manual | ✅ Resolvido | A validação humana está em `PLAN-001-spotter-por-voz.md:916`, no mesmo padrão da T-14 (`:915`). A fábrica ganhou teste (`SpotterServiceAudioTests.cs:19`). Resta a execução manual, rastreada no plano |
| R-03 (round 1) — PRD e SPEC-UI alterados sem justificativa | ⚠️ Persiste | Ver R-01 deste round; aguarda decisão do usuário |
| R-04 (round 1) — Clipes na taxa antiga até recarregar | ⚠️ Persiste | Ver R-03 deste round |
| R-05 (round 1) — `Open` síncrono na thread da UI | ⚠️ Persiste | Ver R-04 deste round |

---

## Conclusão

O round 2 fechou o que era técnico. O loop de reabertura sumiu, com testes que descrevem os três caminhos de nova tentativa (nenhuma tentativa enquanto o dispositivo segue listado, nova tentativa quando sai e volta da lista, nova tentativa quando há nova escolha). A fábrica da saída agora é discriminada por teste, e a prova em hardware ficou rastreada no plano, como o projeto já faz com outras tarefas. A CI está verde com AOT.

Falta uma decisão, não código: aceitar ou não as mudanças de PRD e SPEC-UI feitas junto com a implementação (R-01). As sugestões podem ir para uma tarefa de melhoria.

**Próximos passos sugeridos:**

- Decidir e registrar o aceite do R-01.
- Executar os itens 19-22 do roteiro manual e marcar `PLAN-001-spotter-por-voz.md:916`.
- Avaliar R-02, R-03 e R-04 nesta tarefa ou numa tarefa de melhoria.
