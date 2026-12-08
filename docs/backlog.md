# Backlog de ideias

Ideias aprovadas que ainda não viraram PRD. Cada uma entra no pipeline (PRD → plano → execução) antes de qualquer código. O trabalho pendente da 0.1.x está no [PLAN-001](plans/PLAN-001-spotter-por-voz.md).

## PRD-002: mensagens de corrida (proposta)

> Virou o [PRD-002](prds/PRD-002-mensagens-de-corrida.md) em 2026-12-08, só para o Le Mans Ultimate. A tabela abaixo fica como registro da ideia.

O RaceSpotter passaria a falar também sobre a corrida, e não só sobre o carro ao lado, como o rádio do próprio jogo faz. As frases e as vozes seriam nossas, porque os áudios dos jogos não podem ser reutilizados.

| Categoria | Exemplos | Dado no LMU (`LMU_Data`) |
|---|---|---|
| Tempo de volta | "1 minuto, 32 e 4. Melhor volta!" · "Três décimos mais lento" | `mLastLapTime`, `mBestLapTime`, setores |
| Posição | "P5." · "Ganhou uma posição!" | `mPlace`, posição na classe |
| Gaps | "Carro da frente a 1,2 s." | `mTimeGapCarAhead/Behind` |
| Bandeiras | "Amarela no setor 2." · "Safety car!" · "Verde!" | `mSectorFlag`, `mYellowFlagState`, `mGamePhase` |
| Corrida | "Última volta!" · "Faltam 10 minutos." | voltas e tempo restante, luzes de largada |
| Pit | "Box nesta volta." · "Limitador!" | estado do pit, limitador |
| Combustível e energia | "Combustível para 3 voltas." | `mFuel`, bateria, energia virtual |

**Pontos técnicos já identificados:**
- **Números falados:** um leitor de números em pt-BR, com as regras de "e" e de gênero ("um minuto", "trinta e dois e quatro"), e os áudios dos números gerados com a voz do pacote (ADR-005).
- **Prioridades:** o spotter continua interrompendo tudo, e as mensagens de corrida usam a fila normal do mixer.
- **Referência do que o jogo fala:** a lista de eventos do pacote de comentários do LMU (`Installed/Commentary/.../CommentaryEnglish-USA.mas`). Usar só os nomes, sem reutilizar áudio.
