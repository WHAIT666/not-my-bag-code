# Formato comum para provar as regras

Só define como se escrevem os cenários e os resultados. **As regras estão em MECANICAS.md.** Se o texto não disser o que fazer, escolhe a leitura mais natural e regista a dúvida.

Função a programar: `ronda(cenario: dict) -> dict`, em Python, só com a biblioteca padrão. Joga uma ronda (uma estação). Movimento, vista e voz ficam de fora: supõe-se que quem age está no sítio certo.

## Cenário

```json
{"players": ["A","B","C","D"], "station": 1, "stations": 5, "noise_rule": true,
 "rooms": {"A":"C1","B":"C2","C":"C3","D":"BG"},
 "objects": {"A":{"id":"queijo","size":"P","trait":"cheiroso"}},
 "clock": {"notice":30.0,"tunnel":55.0,"brake":75.0},
 "draws": {"notice":0.42,"brake":[0.1,0.7,0.3,0.9,0.2,0.5]},
 "order": {"queijo":0.31},
 "events": [], "votes": {"queijo":{"A":"B","B":null}}}
```

- `players`: por ordem do Embarque. `rooms`: sala da mala de cada jogador. `objects`: chave = verdadeiro dono.
- `clock` e os tempos dos eventos são segundos desde o início da Viagem. Eventos por ordem de tempo; com o mesmo tempo, vale a ordem da lista.
- **Sorteio com peso:** candidatos pela ordem de `players`; escolhe-se o primeiro cuja soma acumulada de pesos, a dividir pelo total, seja maior do que o número sorteado. `draws.brake` gasta-se por ordem, um por mala.
- `order`: desempate entre objetos do mesmo valor, do menor para o maior.
- `votes`: por objeto, em quem cada um tentou votar. `null` ou ausente = não votou a tempo. Pode haver votos ilegais.

Cada evento é um dicionário com o campo `type`, que tem o nome da tabela. `size` é `P` ou `G`. `trait` é `sujo`, `barulhento`, `cheiroso`, `vivo` ou `normal`. As salas são `C1`, `C2`, `C3`, `BG` (bagagens), `RES` (restaurante) e `COR` (corredor).

| `type` | Campos | |
|---|---|---|
| `open` | t, p, bag | Começa a abrir a mala de `bag` |
| `close` | t, p | Fecha a mala que tem aberta |
| `take` | t, p, obj | Tira o objeto da mala que tem aberta |
| `put` | t, p | Mete o que leva na mala que tem aberta |
| `pass` | t, p, to, accept | Passa o que leva a outro |
| `noise` | t, p, room, kind | `shout`, `laugh`, `whistle`, `knock`, `talk`, `whisper`, `step` |
| `ring` | t, obj, room | O objeto toca nessa sala |
| `leave` | t, p | Sai da partida |

`laugh` é sempre uma gargalhada muito alta. A sala indicada em `noise` e `ring` está sempre certa. Um `ring` de um objeto que não é barulhento ignora-se. Se faltarem números em `draws.brake`, usa-se 0.

Um evento que as regras não permitem é ignorado. Não há eventos depois da travagem.

## Resultado

```json
{"spent": {"A":0}, "points_before": {"C1":0}, "points_after": {"C1":0},
 "notice_bag": "A", "opened": ["A","C"],
 "final": {"queijo":"bag:A"},
 "trials": [{"obj":"queijo","against":"A","convicted":"B"}],
 "untried": [], "stained": ["C"], "coins": {"A":1}}
```

- `spent`: pontos de barulho gastos por jogador, com todos na lista. `points_before` e `points_after`: pontos por sala antes e depois do aviso, só com salas acima de zero.
- `opened`: por ordem, com a mala do aviso primeiro. `final`: `bag:X`, ou `held:X` se X foi apanhado com ele. Inclui todos os objetos.
- `trials`: por ordem. `against` é o dono da mala ou quem foi apanhado. `convicted` é `null` se ninguém pagar. `untried`: encontrados e confiscados sem julgamento, por ordem alfabética.
- `stained`: por ordem alfabética, incluindo quem saiu. `coins`: ganho ou perda nesta estação, para todos os que estavam no Embarque.
