# Review: T-13 — Fatia de validação de layout ao conectar (round 5)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-003)
> **SPEC-UI:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md` (UI-01, UI-02)
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-01
> **Round:** 5
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O round 5 resolveu o bloqueio do round 4: o mutante M3 agora derruba 2 testes. O R-03 e o R-04 do round 4 também foram resolvidos. O build não gera avisos, e os 127 testes passam.

O bloqueio novo está na reconexão depois da espera de 30 s. O código mantém o aviso aceso ao reconectar e só o apaga quando chega dado novo (`TelemetryPump.cs:130-135`), e o `lmu.md:54` documenta isso. Mesmo assim, o mutante P6, que apaga o aviso ao reconectar, passa em todos os testes.

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 1 |
| Importante | 1 |
| Sugestão   | 1 |
| **Total**  | **3** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras (RN) | RN-23 | Tamanho, invariantes e aviso aceso durante a espera | ⚠️ Nenhum teste da reconexão sem dado novo (R-01) |
| Cenários (CA) | CA-21 | Adaptador, loop e texto | ⚠️ Parcial (R-01) |
| Decisões base (ADR) | ADR-003 | Respeitada | ✅ |
| Critérios de aceite | 2 | 2 atendidos no código | ⚠️ R-01 |
| Telas e estados (UI) | UI-01, UI-02 (layoutIncompativel) | Os dois | ✅ |
| Testes prometidos | 2 grupos | Os 2 existem | ✅ |

---

## Contexto da implementação

### Stack detectada

- .NET 10 NativeAOT (C#), Avalonia 12 com interface em código, xUnit v3 sobre Microsoft.Testing.Platform e BenchmarkDotNet.
- **Fonte:** proposta arquitetural, seção 6.2, e os `.csproj`.

### Padrões específicos aplicados

Todos respeitados:
- **Caminho crítico sem alocação:** `TelemetryPump.cs:85-89`, `:130-135`.
- **Só leitura:** `LmuTelemetrySource.cs:77`, `:82`.
- **Nomes `CA_XX_*`.**
- **Coleção `UiText`:** `UiTextCollection.cs:4`.

### Escopo do diff

- **Arquivos:** 23
- **Linhas:** +1915 / -150
- **Commits:** 10; o deste round é o `47e3cc6`, só com testes e documentos
- **`check_commit.py`:** 0 erros nos 10.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — Nenhum teste confere que o aviso continua aceso quando o app reconecta sem dado novo (o mutante P6 sobreviveu)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-23, CA-21, UI-01.layoutIncompativel, UI-02.layoutIncompativel
- **Evidência:** `src/RaceSpotter.Runtime/TelemetryPump.cs:102-106` (reconexão) e `:130-135` (o aviso só some com dado novo); `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:66-67` e `:76-80`; `docs/telemetry/lmu.md:54`.
- **Descrição:** apagar o aviso ao reconectar (P6) não quebra nenhum teste. Mas o comportamento muda:
  - Com o jogo parado no menu, o status passaria de "incompatível" para "Conectado" sem nenhum dado validado.
  - Em sessão, com o jogo ainda incompatível, o aviso piscaria a cada 30 s.
- **Por que é Bloqueante:** mutante sobrevivente em código novo.
- **Sugestão de correção:** depois de `Step(IncompatibleRetry)`, conferir que o pump está conectado e que o aviso continua aceso; em `Aviso_some_quando_chega_dado_novo`, conferir que o aviso só some no passo com `NewData`.

### 🟡 Importantes

#### R-02 — A validação no jogo continua pendente

- **Eixo:** 3. Aderência ao spec / 5. Qualidade
- **Referência cruzada:** RN-23
- **Evidência:** `docs/telemetry/lmu.md:56`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:83` e `:220-224`
- **Descrição:** ninguém confirmou no LMU real a capacidade do `LMU_Data` nem os valores das guardas nas transições. Se a capacidade real for outra, a checagem recusa um jogo compatível.
- **Sugestão de correção:** rodar o roteiro no LMU antes da release.

### 🟢 Sugestões

#### R-03 — A limpeza do aviso de jogo desligado em `TryConnectAny` é redundante

- **Evidência:** `src/RaceSpotter.Runtime/TelemetryPump.cs:178-187` repete `:85-89`
- **Sugestão:** remover o bloco e deixar só o `continue`.

---

## Cobertura por RN (Implementa)

### RN-23

- **Como foi implementada:**
  - **Tamanho:** `LmuTelemetrySource.cs:82-88`.
  - **Invariantes:** `:216-225`.
  - **Aviso no loop:** `TelemetryPump.cs:117-127`, `:194-197`.
  - **Limpezas do aviso:** `:85-89`, `:130-135`, `:198-202`.
  - **Texto:** `StatusText.cs:20-23`.
- **Asserções:**
  - `Assert.True(source.IsLayoutIncompatible)` (`LmuConnectionTests.cs:47`, `:75`)
  - `Assert.Equal(ReadResult.LayoutMismatch, …)` (`:64`, `:120`)
  - `Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame)` durante a espera (`TelemetryPumpTests.cs:44`, `:46`, `:62`, `:64`)
- **Status:** ⚠️ Implementada; falta a reconexão sem dado novo (R-01).

## Cobertura por CA (Valida)

### CA-21

- **Testes e asserções:**
  - **Não conecta:** `LmuConnectionTests.cs:45-47`, `:74-75`.
  - **Invariantes:** `:59-64`, `:115-120`, `:200`.
  - **Não lê:** `TelemetryPumpTests.cs:56-57`.
  - **Aviso:** `TelemetryPumpTests.cs:40-64`, `StatusTextTests.cs:31-33`.
- **Status:** ⚠️ Parcial (R-01).

---

## Sensor de discriminação

- **Profundidade:** completa, com 10 mutações: M3 reaplicada e 9 novas.
- **Isolamento:** worktree em `D:\rs-sensor-t13r5`, removida ao final. O `git status` da árvore real ficou igual ao de antes.
- **Resultado:** 8 mortos, 1 sobrevivente e 1 equivalente.

| # | Arquivo:linha | Mutação | Morto? |
|---|---|---|---|
| M3 | `TelemetryPump.cs:85` | Condição reduzida | ✅ |
| P1 | `TelemetryPump.cs:198-202` | Limpeza "o jogo fechou" removida | ✅ |
| P2 | `TelemetryPump.cs:194-197` | O aviso da recusa na conexão não acende | ✅ |
| P3 | `TelemetryPump.cs:123` | Espera de 30 s → 1 s | ✅ |
| P4 | `TelemetryPump.cs:132-135` | O aviso não some com dado novo | ✅ |
| P5 | `TelemetryPump.cs:181-184` | Limpeza redundante removida | ➖ Equivalente (R-03) |
| P6 | `TelemetryPump.cs:105` | O aviso some ao reconectar | ❌ R-01 |
| P7 | `LmuTelemetrySource.cs:148` | `<` → `<=` | ✅ |
| P8 | `LmuTelemetrySource.cs:157` | A contagem não zera | ✅ |
| P9 | `LmuTelemetrySource.cs:83` | `!=` → `<` | ✅ |

---

## Cobertura por UI (Telas)

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `UI-01.layoutIncompativel` | Sim | ✅ | `src/RaceSpotter.App/App.cs:159`, `StatusText.cs:20-23` |
| `UI-02.layoutIncompativel` | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:48-51` |

---

## Verificação da Decisão Arquitetural

### ADR-003

- **Implementação:** o contrato ganhou `IsLayoutIncompatible`; a validação fica no adaptador, só com leitura; o loop só consome o resultado.
- **Evidência:** `src/RaceSpotter.Telemetry/ITelemetrySource.cs:32-36`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:77`, `:82-88`, `:216-225`; `src/RaceSpotter.Runtime/TelemetryPump.cs:117-127`
- **Conformidade:** ✅

---

## Round anterior

Comparação com `REVIEW-T-13-2026-12-01-round4.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (aviso apagado na espera, M3) | ✅ Resolvido | `TelemetryPumpTests.cs:43-46`, `:61-64`; M3 morreu |
| R-02 (validação no jogo) | ⚠️ Persiste | Ver R-02 deste round |
| R-03 (jogo fechado durante a espera) | ✅ Resolvido | Documentado em `docs/telemetry/lmu.md:54` |
| R-04 ("conectando" na SPEC-UI) | ✅ Resolvido | `docs/prototype/SPEC-UI-001-spotter-por-voz.md:83`, `:120` |

---

## Conclusão

O round 5 fechou o round 4. A validação no adaptador está bem discriminada; falta proteger com teste o comportamento escolhido para a reconexão.

**Próximos passos sugeridos:**
- Resolver o R-01 reforçando as asserções de `TelemetryPumpTests.cs`.
- Validar no LMU real (R-02) antes da release.
- O R-03 fica a critério do autor.
