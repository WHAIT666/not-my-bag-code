# Formato comum para programar o serviço de bordo (secção 14 de docs/MECANICAS.md)

Programa em Python só com a biblioteca de origem, sem ver outra implementação. Um ficheiro `servico.py` com `def corre(caso: dict) -> dict`, e uso `python servico.py casos.jsonl saida.jsonl` (um caso por linha, uma resposta por linha, mesma ordem).

Programa o que está escrito em MECANICAS.md (secções 4, 5, 6, 13 e 14). Onde o texto não decidir, escolhe a leitura que te parecer mais natural e **regista a dúvida** em `duvidas.md`: número da regra, situação concreta, o que escolheste, a outra leitura possível. Não perguntes nada e não consultes o código do jogo nem as simulações.

## Caso (tempos em milissegundos desde o início da Viagem)
```
{"n": 4, "casa": [0,1,2,3],             # sala onde está a mala de cada jogador (0 a 5); duas malas podem estar na mesma sala
 "grande": [true,false,true,false],      # tamanho do objeto de cada um (o objeto i é do jogador i)
 "aviso": 30000, "mala_aviso": 2, "tunel": 55000, "travagem": 78000, "ultima": false, "regra_barulho": true,
 "campainhas": [{"t": 5000, "sala": 1, "tipo": "sopa"|"janela"|"dois"}, ...],   # já sorteadas; aplica tu a regra do túnel à hora
 "acoes": [ ... por ordem de tempo; no mesmo instante, pela ordem da lista ... ]}
```
O fecho é aviso + 15 000. As malas começam com o objeto do dono lá dentro. Sala 6 = restaurante (balcão), 7 = corredor.

Ações: `{"t":..,"j":jogador,"a":...}` com `a`:
- `"ir","sala":s`: passa a estar na sala s nesse instante, junto do sítio que lhe interessar (distâncias cumpridas). Conta como andar.
- `"abrir","mala":m` / `"fechar"` / `"tirar","obj":o` / `"meter"` (na mala aberta) : regras 4 a 7. Só na sala da mala.
- `"tabuleiro"`: pegar num tabuleiro, ao balcão. `"devolver"`: devolvê-lo ao balcão.
- `"tapar"`: pôr debaixo da tampa o objeto que leva. `"destapar"`: tirá-lo de lá para si.
- `"servir"`: começar a servir a campainha da sala onde está. Fica a servir até acabar, a não ser que faça outra coisa que cancele.
- `"levantar","alvo":k`: levantar a tampa do tabuleiro de k, na mesma sala.
- `"gritar"`: barulho dessa pessoa na sala onde está.
- `"sair"`: sai da partida.
Uma ação proibida não tem efeito.

## Resposta
```
{"aceites": [true/false por ação],
 "campainhas": [{"toca": t ou null se nunca chega a tocar, "servida": t ou null, "por": [jogadores por ordem crescente], "queixa": t ou null}, ...],
 "gorjetas": [moedas de gorjeta de cada um no fim, já a dobrar se for a última],
 "barulho_aviso": [pontos por sala 0 a 5 que contam para o aviso], "barulho_travagem": [idem para a travagem],
 "onde": [para cada objeto: "mala m" | "casaco j" | "mao j" | "tampa j" no instante da travagem],
 "tabuleiro": [para cada jogador, "nada" | "sopa" | "objeto" no instante da travagem],
 "apanhados": [jogadores apanhados com um objeto na travagem, por ordem crescente]}
```

## Acertos ao formato (segunda passagem)
- "aceites": `ir` é sempre true enquanto a pessoa está na partida, mesmo para a sala onde já está, e conta como andar. `gritar` é true sempre que se pode agir, mesmo que não dê pontos. `fechar` sem mala aberta ou a abrir, `abrir` a que já está aberta ou a abrir, e `servir` repetido são false.
- `"tabuleiro"` com um tabuleiro vazio na mão, ao balcão, enche-o (true). Com sopa ou com objeto é false.
- Na resposta, "tabuleiro" passa a ter "vazio" quando a pessoa tem um tabuleiro sem nada. "nada" é não ter tabuleiro.
- Uma campainha a quem serviram um objeto continua com `servida` null até alguém a servir bem.
- `servir` numa sopa com um tabuleiro vazio, ou sem tabuleiro, é false.
- `onde`: durante os 3 s da regra 41 o objeto está na "mao j". Quem está nesses 3 s só tem `ir`, `gritar` e `sair` aceites.
