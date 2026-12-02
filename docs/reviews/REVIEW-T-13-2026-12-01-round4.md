# Review: T-13 — Fatia de validação de layout ao conectar (round 4)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-003)
> **SPEC-UI:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md` (UI-01, UI-02)
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-01
> **Round:** 4
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O round 4 resolveu o bloqueio do round 3: os mutantes N3 e N7 morreram, e o ramo "conectando" saiu do código. O build não gera avisos, e os 127 testes passam, com 5 execuções seguidas verdes de cada projeto.

O bloqueio novo está na limpeza do aviso, no início do `TelemetryPump.Step` (`TelemetryPump.cs:85`). Dá para reduzir a condição a `_incompatibleGame != GameId.None` sem que nenhum teste falhe (mutante M3). Com essa mutação, o aviso some no passo seguinte à recusa e fica apagado durante os 30 s de espera, o que quebra o "mostra um aviso" do CA-21.

**Findings por severidade:**

| Severidade | Quantidade |
|------------|------------|
| Bloqueante | 1 |
| Importante | 1 |
| Sugestão   | 2 |
| **Total**  | **4** |

**Cobertura da tarefa:**

| Item | Esperado | Entregue | Status |
|------|----------|----------|--------|
| Regras (RN) | RN-23 | Tamanho, invariantes e as guardas do índice do jogador cobertas | ⚠️ Sem teste de que o aviso continua aceso durante a espera (R-01) |
| Cenários (CA) | CA-21 | Adaptador, loop e texto | ⚠️ R-01 |
| Decisões base (ADR) | ADR-003 | Respeitada | ✅ |
| Critérios de aceite | 2 | 2 atendidos no código | ⚠️ "mostra o aviso" não é discriminado no loop (R-01) |
| Telas e estados (UI) | UI-01, UI-02 (layoutIncompativel) | Os dois | ✅ |
| Testes prometidos | 2 grupos | Os 2 existem | ✅ |

---

## Contexto da implementação

### Stack detectada

- .NET 10 NativeAOT (C#), Avalonia 12 com interface em código, xUnit v3 sobre Microsoft.Testing.Platform e BenchmarkDotNet.
- **Fonte:** proposta arquitetural, seção 6.2, e os `.csproj`.

### Padrões específicos aplicados

- **Caminho crítico sem alocação: respeitado.** O bloco novo (`TelemetryPump.cs:85-89`) só roda sem fonte conectada.
- **Só leitura: respeitado** (`LmuTelemetrySource.cs:77`, `:82`).
- **Paridade de `UiText`: respeitada.** A chave `status.detected` saiu dos dois idiomas.

### Escopo do diff

- **Arquivos:** 22
- **Linhas:** +1704 / -149
- **Commits:** 8; o deste round é o `6c36a0f`
- **`check_commit.py`:** 0 erros nos 8.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — Nenhum teste confere que o aviso continua aceso durante a espera de 30 s (o mutante M3 sobreviveu)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-23, CA-21, UI-01.layoutIncompativel, UI-02.layoutIncompativel
- **Evidência:** `src/RaceSpotter.Runtime/TelemetryPump.cs:85` (condição); `tests/RaceSpotter.Runtime.Tests/TelemetryPumpTests.cs:55-59`, que conferem só `ConnectAttempts`. Em `:37-40` e `:104-106`, o aviso só é conferido no primeiro passo.
- **Descrição:** com a mutação M3, os 127 testes passam, mas o comportamento muda:
  - na recusa por leitura, o aviso se apaga no passo seguinte e o usuário fica 30 s sem aviso;
  - na recusa por conexão, o aviso pisca a cada 1 s.
- **Por que é Bloqueante:** mutante sobrevivente em código novo.
- **Sugestão de correção:** reforçar as asserções que já existem. Conferir `IncompatibleGame` depois de `Step(At(1))` e `Step(At(29.9))`, e na recusa por conexão, depois de um segundo passo antes de `ConnectInterval`.

### 🟡 Importantes

#### R-02 — A validação no jogo continua pendente

- **Eixo:** 3. Aderência ao spec / 5. Qualidade
- **Referência cruzada:** RN-23
- **Evidência:** `docs/telemetry/lmu.md:56`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:82-83` e `:216-225`
- **Descrição:** ninguém confirmou no LMU real a capacidade do `LMU_Data` nem os valores das guardas nas transições de sessão.
- **Sugestão de correção:** rodar o roteiro no LMU antes da release e registrar os valores em `lmu.md`.

### 🟢 Sugestões

#### R-03 — Se o jogo fecha durante a espera de 30 s, o aviso continua até o fim da espera

- **Evidência:** `src/RaceSpotter.Runtime/TelemetryPump.cs:85-94` e `:198-202`; `docs/telemetry/lmu.md:54`
- **Sugestão:** documentar isso em `lmu.md`.

#### R-04 — A SPEC-UI ainda diz que o texto "conectando" existe no `StatusText`

- **Evidência:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md:83`
- **Sugestão:** trocar por "texto removido; ver lacuna 7".

---

## Cobertura por RN (Implementa)

### RN-23

- **Como foi implementada:**
  - **Tamanho:** `LmuTelemetrySource.cs:82-88`.
  - **Invariantes:** `:216-225`, por leituras seguidas (`:144-157`).
  - **Aviso no loop:** `TelemetryPump.cs:117-127`.
  - **Limpezas do aviso:** `:85-89`, `:130-135` e `:178-202`.
  - **Texto:** `StatusText.cs:20-23`.
- **Asserções:**
  - `Assert.True(source.IsLayoutIncompatible)` (`LmuConnectionTests.cs:47`, `:75`)
  - `Assert.Equal(ReadResult.LayoutMismatch, …)` (`:64`, `:120`)
  - `Assert.False(source.IsLayoutIncompatible)` nos limites válidos (`:168`)
  - `Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame)` (`TelemetryPumpTests.cs:40`, `:52`, `:106`)
- **Status:** ⚠️ Implementada; falta provar que o aviso continua aceso durante a espera (R-01).

## Cobertura por CA (Valida)

### CA-21

- **Testes:**
  - `LmuConnectionTests.cs:45-47`, `:74-75`, `:115-120`, `:200`, `:209`
  - `TelemetryPumpTests.cs:50-59`
  - `StatusTextTests.cs:31-33`
- **Asserções:**
  - não conecta (`:45-47`)
  - `LayoutMismatch` no 10º frame (`:120`)
  - o loop desconecta e adia (`TelemetryPumpTests.cs:57-59`)
  - o texto aparece (`StatusTextTests.cs:31-33`)
- **Status:** ⚠️ Parcial (R-01).

---

## Sensor de discriminação

- **Profundidade:** completa, com 8 mutações: N3 e N7 reaplicadas e 6 novas.
- **Isolamento:** worktree em `D:\rs-sensor-t13r4`, removida ao final. O `git status` da árvore real ficou igual ao de antes.
- **Resultado:** 6 mortos, 1 sobrevivente e 1 equivalente.

| # | Arquivo:linha | Mutação | Morto? |
|---|---|---|---|
| N3 | `LmuTelemetrySource.cs:222` | Guarda `PlayerHasVehicle == 0 \|\|` removida | ✅ |
| N7 | `LmuTelemetrySource.cs:222` | Guarda `ActiveVehicles == 0 \|\|` removida | ✅ |
| M1 | `TelemetryPump.cs:88` | Limpeza do aviso removida | ✅ |
| M2 | `TelemetryPump.cs:85` | `!_isEnabled` → `_isEnabled` | ✅ |
| M4 | `TelemetryPump.cs:85-94` | Limpeza movida para depois do retorno antecipado | ✅ |
| M5 | `StatusText.cs:37` | O fallback vira `status.connected` | ✅ |
| M6 | `StatusText.cs:37` | O ramo antigo volta | ➖ Equivalente (estado inalcançável) |
| M3 | `TelemetryPump.cs:85` | A condição vira só `_incompatibleGame != GameId.None` | ❌ R-01 |

---

## Cobertura por UI (Telas)

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `UI-01.layoutIncompativel` | Sim | ✅ | `src/RaceSpotter.App/App.cs:159`, `StatusText.cs:20-23` |
| `UI-02.layoutIncompativel` | Sim | ✅ | `src/RaceSpotter.App/Pages/DashboardPage.cs:48-51` |

---

## Verificação da Decisão Arquitetural

### ADR-003

- **Implementação:**
  - o contrato ganhou `IsLayoutIncompatible`;
  - a validação fica no adaptador;
  - o acesso continua só leitura;
  - as mudanças deste round ficam só no loop e no texto.
- **Evidência:**
  - `src/RaceSpotter.Telemetry/ITelemetrySource.cs:32-36`
  - `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:82-88`, `:216-225`
  - `src/RaceSpotter.Runtime/TelemetryPump.cs:117-127`
- **Conformidade:** ✅

---

## Round anterior

Comparação com `REVIEW-T-13-2026-12-01-round3.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (guardas do índice sem teste) | ✅ Resolvido | `LmuConnectionTests.cs:127-128`, `:142-153`; N3 e N7 mortos |
| R-02 (validação no jogo) | ⚠️ Persiste | Ver R-02 deste round |
| R-03 (aviso durante a espera) | ⚠️ Resolvido em parte | Jogo desligado resolvido (`TelemetryPump.cs:85-89`); jogo fechado continua sem documentação (R-03 deste round); o código novo trouxe o R-01 deste round |
| R-04 (ramo "conectando") | ✅ Resolvido | `StatusText.cs:36-37`; resta o texto na SPEC-UI (R-04 deste round) |

---

## Conclusão

O round 4 fechou o round 3. Falta um teste que prove que o aviso continua aceso enquanto o app espera os 30 s.

**Próximos passos sugeridos:**
- Resolver o R-01 reforçando as asserções de `TelemetryPumpTests.cs`.
- Validar no LMU real (R-02) antes da release.
- R-03 e R-04 ficam a critério do autor.
