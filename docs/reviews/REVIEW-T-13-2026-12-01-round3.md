# Review: T-13 — Fatia de validação de layout ao conectar (round 3)

> **Plano de referência:** `docs/plans/PLAN-001-spotter-por-voz.md`
> **PRD de referência:** `docs/prds/PRD-001-spotter-por-voz.md`
> **Arquitetura de referência:** `docs/architecture/proposta-arquitetural.md` (ADR-003)
> **SPEC-UI:** `docs/prototype/SPEC-UI-001-spotter-por-voz.md` (UI-01, UI-02)
> **Reviewer:** Claude (sub-agente verificador, contexto independente)
> **Data:** 2026-12-01
> **Round:** 3
> **Recomendação final:** ⛔ Bloqueado

---

## Sumário executivo

O round 3 resolveu os quatro bloqueios do round 2:
- a suíte ficou verde em 35 execuções paralelas do `Runtime.Tests`;
- os mutantes S1 a S4 morreram;
- o `conectando` saiu da tarefa;
- o aviso agora some quando o jogo é desligado.

O build não gera avisos, e 85 testes passam (mais 39 do `Telemetry.Tests`).

O sensor achou um bloqueio novo. A invariante do índice do jogador tem duas condições de guarda, `PlayerHasVehicle == 0` e `ActiveVehicles == 0`, e nenhum teste cobre essas condições. Dá para remover qualquer uma das duas sem que nenhum teste falhe (mutantes N3 e N7). Sem elas, o layout pode ser declarado incompatível por engano, e o spotter fica desligado por 30 s.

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
| Regras (RN) | RN-23 | Tamanho por igualdade e invariantes por 10 leituras seguidas | ⚠️ Guardas do índice do jogador sem teste (R-01) |
| Cenários (CA) | CA-21 | Adaptador, loop e texto cobertos | ⚠️ R-01 |
| Decisões base (ADR) | ADR-003 | Respeitada | ✅ |
| Critérios de aceite | 2 | 2 atendidos | ✅ |
| Telas e estados (UI) | UI-01 (layoutIncompativel), UI-02 (layoutIncompativel) | Os dois | ✅ |
| Testes prometidos | 2 grupos | Os 2 existem | ✅ |

---

## Contexto da implementação

### Stack detectada

- .NET 10 NativeAOT (C#), Avalonia 12 com interface em código, xUnit v3 sobre Microsoft.Testing.Platform e BenchmarkDotNet.
- **Fonte:** proposta arquitetural, seção 6.2, e os `.csproj`.

### Padrões específicos aplicados

- **Caminho crítico sem alocação: respeitado.** O trecho novo (`TelemetryPump.cs:174-178`) só compara e atribui um enum `volatile`, fora do caminho de leitura.
- **Só leitura: respeitado** (`LmuTelemetrySource.cs:77`, `:82`).
- **Nomes `CA_XX_*` e paridade de `UiText`: respeitados** (`StatusTextTests.cs:54`).

### Escopo do diff

- **Arquivos:** 21
- **Linhas:** +1444 / -145
- **Commits:** 6; o deste round é o `e5cce43`
- **`check_commit.py`:** 0 erros nos 6.

---

## Findings detalhados

### 🔴 Bloqueantes

#### R-01 — As guardas da invariante do índice do jogador não têm teste (N3 e N7 sobreviveram)

- **Eixo:** 4. Cobertura de teste
- **Referência cruzada:** RN-23, CA-21
- **Evidência:**
  - Código: `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:222`
  - Testes: `tests/RaceSpotter.Telemetry.Tests/Lmu/LmuConnectionTests.cs:97-101` e `:140-144`, os dois com `PlayerHasVehicle = 1`
  - Na memória zerada do menu (`:215-227`), as duas guardas são 0 ao mesmo tempo, então uma cobre a outra.
- **Descrição:** cada guarda pode ser removida sem que nenhum teste falhe.
  - **N3:** sem `PlayerHasVehicle == 0 ||`, um espectador ou um replay com `PlayerVehicleIdx` antigo vira layout incompatível.
  - **N7:** sem `ActiveVehicles == 0 ||`, o menu com `PlayerHasVehicle` ainda em 1 vira layout incompatível.

  Nos dois casos, o app mostra o aviso vermelho e só tenta de novo 30 s depois (`TelemetryPump.cs:116-117`).
- **Por que é Bloqueante:** mutante sobrevivente em código novo.
- **Sugestão de correção:** dois casos válidos na `Theory` de limites:
  - `PlayerHasVehicle = 0`, `ActiveVehicles = 3`, `PlayerVehicleIdx = 7`;
  - `PlayerHasVehicle = 1`, `ActiveVehicles = 0`.

### 🟡 Importantes

#### R-02 — A validação no jogo continua pendente

- **Eixo:** 3. Aderência ao spec / 5. Qualidade
- **Referência cruzada:** RN-23
- **Evidência:** `docs/telemetry/lmu.md:56`; `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:83` e `:148`
- **Descrição:** é o mesmo R-05 do round 2. Ninguém confirmou no LMU real nem a capacidade exata do `LMU_Data` nem os valores das invariantes nas transições de sessão.
- **Sugestão de correção:** rodar o roteiro no LMU antes da release e registrar em `lmu.md` a capacidade e os valores de `PlayerHasVehicle` e `PlayerVehicleIdx` fora do carro.

### 🟢 Sugestões

#### R-03 — Depois de uma recusa na leitura, o aviso dura até 30 s mesmo com o jogo desligado ou fechado

- **Evidência:** `src/RaceSpotter.Runtime/TelemetryPump.cs:85-88`, `:117`, `:172-178`; `docs/telemetry/lmu.md:54`
- **Sugestão:** limpar o aviso de um jogo desligado antes do retorno antecipado, ou documentar a espera.

#### R-04 — O ramo "conectando" ficou no `StatusText` como código morto

- **Evidência:** `src/RaceSpotter.Runtime/StatusText.cs:37-38`; a SPEC-UI ainda cita o texto em `:110` e `:255`
- **Sugestão:** remover o ramo ou marcá-lo como reservado para a lacuna 7, e alinhar a SPEC-UI.

---

## Cobertura por RN (Implementa)

### RN-23

- **Como foi implementada:**
  - **Tamanho:** `LmuTelemetrySource.cs:82-88`.
  - **Invariantes:** `:216-225`, por leituras seguidas (`:144-157`).
  - **Aviso:** `TelemetryPump.cs:113-118` e `:188-191`, depois `StatusText.cs:21-24`, `DashboardPage.cs:48-51` e `App.cs:159`.
- **Asserções:**
  - `Assert.True(source.IsLayoutIncompatible)` (`LmuConnectionTests.cs:47`, `:75`)
  - `Assert.Equal(ReadResult.LayoutMismatch, …)` (`:64`, `:120`)
  - `Assert.False(source.IsLayoutIncompatible)` nos limites válidos (`:154`)
  - `Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame)` (`TelemetryPumpTests.cs:40`, `:52`)
- **Status:** ⚠️ Implementada; as guardas do índice do jogador não têm teste (R-01).

## Cobertura por CA (Valida)

### CA-21

- **Testes:**
  - `LmuConnectionTests.cs:40-48`, `:69-76`, `:85-121`, `:173-196`
  - `TelemetryPumpTests.cs:44-60`
  - `StatusTextTests.cs:27-34`
- **Asserções:**
  - "não conecta" (`:45-47`)
  - `LayoutMismatch` (`:120`)
  - frames isolados não contam (`:196`)
  - o loop desconecta e adia (`TelemetryPumpTests.cs:57-59`)
  - o texto aparece (`StatusTextTests.cs:31-33`)
- **Status:** ⚠️ Coberto, menos as guardas contra falso positivo (R-01).

---

## Sensor de discriminação

- **Profundidade:** completa, com 12 mutações: S1 a S4 reaplicadas e 8 novas.
- **Isolamento:**
  - Worktree em `D:\rs-sensor-t13r3`, removida ao final.
  - O `git status` da árvore real ficou igual ao de antes.
- **Estabilidade:**
  - `Runtime.Tests` em paralelo: 35 execuções verdes.
  - `Telemetry.Tests`: 23 execuções verdes.
  - Houve uma falha isolada logo depois de recompilar, compatível com o Controle de Aplicativo do Windows.
- **Resultado:** 10 de 12 mortos.

| # | Arquivo:linha | Mutação | Morto? |
|---|---|---|---|
| S1 | `LmuTelemetrySource.cs:223` | `GamePhase <= 9` → `< 9` | ✅ |
| S2 | `LmuTelemetrySource.cs:222` | `PlayerVehicleIdx <` → `<=` | ✅ |
| S3 | `LmuTelemetrySource.cs:221` | Cast `(uint)` removido | ✅ |
| S4 | `LmuTelemetrySource.cs:112` | O `catch` não zera a flag | ✅ |
| N1 | `TelemetryPump.cs:175-178` | O aviso do jogo desligado não é limpo | ✅ |
| N2 | `TelemetryPump.cs:175` | `==` → `!=` | ✅ |
| N4 | `LmuTelemetrySource.cs:220` | `ActiveVehicles <= Max` → `<` | ✅ |
| N5 | `LmuTelemetrySource.cs:224` | `InRealtime <= 1` → `< 1` | ✅ |
| N6 | `LmuTelemetrySource.cs:221` | `NumVehicles <= Max` → `<` | ✅ |
| N8 | `TelemetryPump.cs:172` | Checagem de jogo desligado anulada | ✅ |
| N3 | `LmuTelemetrySource.cs:222` | Guarda `PlayerHasVehicle == 0 \|\|` removida | ❌ R-01 |
| N7 | `LmuTelemetrySource.cs:222` | Guarda `ActiveVehicles == 0 \|\|` removida | ❌ R-01 |

---

## Cobertura por UI (Telas)

| Estado | Especificado | Implementado | Evidência |
|---|---|---|---|
| `UI-01.layoutIncompativel` | Sim | ✅ | `App.cs:159`, `StatusText.cs:21-24` |
| `UI-02.layoutIncompativel` | Sim | ✅ | `DashboardPage.cs:48-51` |

---

## Verificação da Decisão Arquitetural

### ADR-003

- **Implementação:**
  - o contrato ganhou `IsLayoutIncompatible`;
  - a validação fica no adaptador;
  - o acesso continua só leitura;
  - o loop é agnóstico ao jogo.
- **Evidência:**
  - `src/RaceSpotter.Telemetry/ITelemetrySource.cs:32-36`
  - `src/RaceSpotter.Telemetry/Games/Lmu/LmuTelemetrySource.cs:82-88`, `:216-225`, `:77`, `:82`
  - `src/RaceSpotter.Runtime/TelemetryPump.cs:111-118`
- **Conformidade:** ✅ As consequências descritas no ADR batem com o código.

---

## Round anterior

Comparação com `REVIEW-T-13-2026-12-01-round2.md`.

| Item anterior | Status | Comentário |
|---|---|---|
| R-01 (`StatusTextTests` instável) | ✅ Resolvido | `UiTextCollection.cs:3-7`, `StatusTextTests.cs:7-14`; 35 execuções paralelas verdes |
| R-02 (fronteiras sem teste) | ✅ Resolvido | `LmuConnectionTests.cs:97-104`, `:123-155`; S1 a S3 mortos. As guardas vizinhas viraram o R-01 deste round |
| R-03 (limpeza da flag) | ✅ Resolvido | `LmuConnectionTests.cs:157-170`; S4 morto |
| R-04 (`conectando` inalcançável) | ✅ Resolvido | Removido do `Telas:`; marcado como não implementado na SPEC-UI. Resta o ramo morto (R-04 deste round) |
| R-05 (validação no jogo) | ⚠️ Persiste | Ver R-02 deste round |
| R-06 (aviso com o jogo desligado) | ✅ Resolvido, com ressalva | `TelemetryPump.cs:174-178`; ver R-03 deste round |
| R-07 (texto do `lmu.md`) | ✅ Resolvido | `lmu.md:54` |

---

## Conclusão

O round 3 fechou o round 2. Falta cobrir as duas guardas que evitam o falso "incompatível" fora do carro e no menu.

**Próximos passos sugeridos:**
- Resolver o R-01 com os dois casos válidos na `Theory` de limites.
- Validar no LMU real (R-02) antes da release.
- R-03 e R-04 ficam a critério do autor.
