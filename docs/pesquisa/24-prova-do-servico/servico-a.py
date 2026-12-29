"""Serviço de bordo (MECANICAS.md, secções 4, 5, 6, 13 e 14; ../formato.md com os acertos da segunda passagem).

Uso: python servico.py casos.jsonl saida.jsonl

Ordem dentro de um instante (regra 44): relógio > malas que abrem e serviços que
acabam > queixas > campainhas que tocam > ações pela ordem da lista.
No instante da travagem já nada conta (regra 3).

OPCOES guarda só o que o texto ainda não decide (ver duvidas2.md). O primeiro valor
de cada opção é o que se usa; os outros servem para medir.
"""
import json
import sys

SEG = 1000
TUNEL = 8 * SEG
BALCAO = 6
A_VISTA = 3 * SEG   # regra 41
DURACAO = {"sopa": 2 * SEG, "janela": 4 * SEG, "dois": 3 * SEG}

OPCOES = {
    "queixa_no_inicio_do_tunel": ("adia", "conta_ja"),
    "travagem_no_fim_dos_3s": ("mao", "casaco"),
    "acao_no_fim_dos_3s": ("aceita", "recusa"),
    "encher_recomeca_espera": (False, True),
    "tampa_a_abrir_mala": ("pode", "recusa", "cancela_abertura"),
    "qual_serve": ("mais_antiga", "mais_recente"),
}
LEITURAS = {k: v[0] for k, v in OPCOES.items()}


class Ronda:
    def __init__(self, caso, leituras):
        self.L = leituras
        self.caso = caso
        n = self.n = caso["n"]
        self.casa = caso["casa"]
        self.grande = caso["grande"]
        self.aviso = caso["aviso"]
        self.fecho = self.aviso + 15 * SEG
        self.tunel = caso["tunel"]
        self.fim_tunel = self.tunel + TUNEL
        self.travagem = caso["travagem"]

        self.t = 0
        self.presente = [True] * n
        self.sala = list(self.casa)
        self.selada = None
        self.malas = [[i] for i in range(n)]
        self.leva = [None] * n        # objeto que cada um leva, um só, onde quer que vá
        self.na_tampa = [False] * n   # o objeto que leva está debaixo da tampa
        self.tab = [None] * n         # None | "sopa" | "vazio" | "objeto"
        self.livres = 3 if n >= 5 else 2
        self.aberta = [None] * n      # mala aberta
        self.abrindo = [None] * n     # (mala, instante em que abre)
        self.levantado = [None] * n   # última vez que levantaram a tampa do tabuleiro de j
        self.a_vista_ate = [None] * n # fim dos 3 s da regra 41

        self.conta = {"aviso": [0] * 6, "travagem": [0] * 6}
        self.ultimo_barulho = [None] * n
        self.gastos = [0] * n

        self.servico = [None] * n     # (campainha, início, ordem)
        self.ordem = 0
        self.gorjetas = [0] * n
        self.camp = []
        for c in caso["campainhas"]:
            toca = self.fim_tunel if self.no_tunel(c["t"]) else c["t"]
            self.camp.append({"sala": c["sala"], "tipo": c["tipo"], "hora": toca,
                              "limite": self.limite(toca), "toca": None, "ativa": False,
                              "servida": None, "por": [], "queixa": None})

    # ---- tempo ----
    def no_tunel(self, t):
        return self.tunel <= t < self.fim_tunel

    def limite(self, toca):
        """15 s depois de tocar, sem contar o túnel (regra 36)."""
        q = toca + 15 * SEG
        if toca < self.tunel:
            adia = self.L["queixa_no_inicio_do_tunel"] == "adia"
            if q > self.tunel or (q == self.tunel and adia):
                q += TUNEL
        return q

    def fim_do_servico(self, c):
        """[(instante, pessoas)] dos serviços em curso na campainha c."""
        quem = sorted((s[1], s[2], j) for j, s in enumerate(self.servico) if s and s[0] == c)
        d = DURACAO[self.camp[c]["tipo"]]
        if self.camp[c]["tipo"] == "dois":
            return [(quem[1][0] + d, [quem[0][2], quem[1][2]])] if len(quem) >= 2 else []
        return [(ini + d, [j]) for ini, _, j in quem]

    # ---- barulho ----
    def pontos(self, sala):
        """1 ponto na sala, se aqui e agora o barulho contar."""
        if not self.caso["regra_barulho"] or self.no_tunel(self.t) or sala not in self.casa:
            return False
        self.conta["aviso" if self.t < self.aviso else "travagem"][sala] += 1
        return True

    def grito(self, j):
        u = self.ultimo_barulho[j]
        if self.gastos[j] >= 4 or (u is not None and self.t - u < 5 * SEG):
            return False
        if not self.pontos(self.sala[j]):
            return False
        self.gastos[j] += 1
        self.ultimo_barulho[j] = self.t
        return True

    # ---- tabuleiro ----
    def larga_tabuleiro(self, j):
        self.tab[j] = None
        self.livres += 1
        self.na_tampa[j] = False
        self.levantado[j] = None    # um tabuleiro tirado do balcão começa de novo (regra 40)

    # ---- campainhas ----
    def toca(self):
        for c in self.camp:
            if c["hora"] == self.t:
                c["toca"], c["ativa"] = self.t, True

    def encerra(self, c):
        self.camp[c]["ativa"] = False
        self.servico = [None if s and s[0] == c else s for s in self.servico]

    def acaba_servicos(self):
        prontos = [(self.servico[p[-1]][1], self.servico[p[-1]][2], c, p)
                   for c in range(len(self.camp)) for fim, p in self.fim_do_servico(c) if fim == self.t]
        for _, _, c, quem in sorted(prontos):
            camp = self.camp[c]
            if not camp["ativa"]:
                continue
            if camp["tipo"] == "sopa":
                j = quem[0]
                if self.tab[j] == "objeto":     # "Isto não é sopa!": a campainha continua (regra 41)
                    self.servico[j] = None
                    self.grito(j)
                    self.larga_tabuleiro(j)
                    self.a_vista_ate[j] = self.t + A_VISTA
                    continue
                self.larga_tabuleiro(j)
            camp["servida"], camp["por"] = self.t, sorted(quem)
            for j in quem:
                self.gorjetas[j] += 1
            self.encerra(c)

    def queixas(self):
        for i, c in enumerate(self.camp):
            if c["ativa"] and self.t == c["limite"]:
                c["queixa"] = self.t
                self.pontos(c["sala"])
                self.encerra(i)

    # ---- ações: devolvem True se aceites; uma ação recusada não muda nada (regra 7) ----
    def larga_mala(self, j):
        self.aberta[j] = self.abrindo[j] = None

    def mostra_objeto(self, j):
        """Está nos 3 s em que o objeto servido fica à vista (regra 41)."""
        f = self.a_vista_ate[j]
        return f is not None and (self.t < f or self.t == f and self.L["acao_no_fim_dos_3s"] == "recusa")

    def mexe_na_tampa(self, j):
        """Durante os 2 s de abrir uma mala o texto não diz se se pode mexer em tampas."""
        if self.abrindo[j] is None or self.L["tampa_a_abrir_mala"] == "pode":
            return True
        if self.L["tampa_a_abrir_mala"] == "recusa":
            return False
        self.abrindo[j] = None
        return True

    def a_ir(self, j, a):
        self.larga_mala(j)
        self.servico[j] = None
        self.sala[j] = a["sala"]
        return True

    def a_abrir(self, j, a):
        m = a["mala"]
        if not 0 <= m < self.n or self.casa[m] != self.sala[j] or m == self.selada:
            return False
        if self.aberta[j] == m or (self.abrindo[j] and self.abrindo[j][0] == m):
            return False
        self.servico[j] = None
        self.aberta[j] = None
        self.abrindo[j] = (m, self.t + 2 * SEG)
        return True

    def a_fechar(self, j, a):
        if self.aberta[j] is None and self.abrindo[j] is None:
            return False
        self.larga_mala(j)
        return True

    def a_tirar(self, j, a):
        m, o = self.aberta[j], a["obj"]
        if m is None or o not in self.malas[m] or self.leva[j] is not None:
            return False
        self.malas[m].remove(o)
        self.leva[j] = o
        if self.tab[j] and self.grande[o]:      # vai logo para a tampa (regra 38)
            self.na_tampa[j], self.tab[j] = True, "objeto"
        return True

    def a_meter(self, j, a):
        m = self.aberta[j]
        if m is None or self.leva[j] is None or len(self.malas[m]) >= 3:
            return False
        if self.na_tampa[j]:
            self.na_tampa[j], self.tab[j] = False, "vazio"
        self.malas[m].append(self.leva[j])
        self.leva[j] = None
        return True

    def a_tabuleiro(self, j, a):
        if self.sala[j] != BALCAO or self.tab[j] in ("sopa", "objeto"):
            return False
        if self.tab[j] == "vazio":
            self.tab[j] = "sopa"
            if self.L["encher_recomeca_espera"]:
                self.levantado[j] = None
            return True
        if self.livres == 0:
            return False
        self.livres -= 1
        self.tab[j] = "sopa"
        if self.leva[j] is not None and self.grande[self.leva[j]]:
            self.tab[j], self.na_tampa[j] = "objeto", True
        return True

    def a_devolver(self, j, a):
        if self.sala[j] != BALCAO or self.tab[j] in (None, "objeto"):
            return False
        self.larga_tabuleiro(j)
        return True

    def a_tapar(self, j, a):
        if self.tab[j] is None or self.leva[j] is None or self.na_tampa[j] or not self.mexe_na_tampa(j):
            return False
        self.na_tampa[j], self.tab[j] = True, "objeto"
        self.servico[j] = None
        return True

    def a_destapar(self, j, a):
        # Um grande só sai da tampa para uma mala, para outra pessoa ou ao ser servido (regra 38).
        if self.tab[j] != "objeto" or self.grande[self.leva[j]] or not self.mexe_na_tampa(j):
            return False
        self.na_tampa[j], self.tab[j] = False, "vazio"
        self.servico[j] = None
        return True

    def pode_servir(self, j, c):
        camp = self.camp[c]
        if not camp["ativa"] or camp["sala"] != self.sala[j]:
            return False
        if camp["tipo"] == "sopa":
            return self.tab[j] in ("sopa", "objeto")
        return camp["tipo"] == "janela" or sum(1 for s in self.servico if s and s[0] == c) < 2

    def a_servir(self, j, a):
        if self.aberta[j] is not None or self.abrindo[j] is not None or self.servico[j]:
            return False
        quais = [c for c in range(len(self.camp)) if self.pode_servir(j, c)]
        if not quais:
            return False
        self.ordem += 1
        self.servico[j] = (quais[0 if self.L["qual_serve"] == "mais_antiga" else -1], self.t, self.ordem)
        return True

    def a_levantar(self, j, a):
        k = a["alvo"]
        if not 0 <= k < self.n or k == j or not self.presente[k] or self.sala[k] != self.sala[j]:
            return False
        if self.tab[k] is None or self.no_tunel(self.t):
            return False
        if self.levantado[k] is not None and self.t - self.levantado[k] < 5 * SEG:
            return False
        if not self.mexe_na_tampa(j):
            return False
        self.levantado[k] = self.t
        self.servico[j] = None
        return True

    def a_gritar(self, j, a):
        self.grito(j)
        return True

    def a_sair(self, j, a):
        self.larga_mala(j)
        self.servico[j] = None
        if self.leva[j] is not None:            # mesmo selada ou cheia (secção 10)
            self.malas[j].append(self.leva[j])
            self.leva[j] = None
        if self.tab[j] is not None:
            self.larga_tabuleiro(j)
        self.presente[j] = False
        return True

    def age(self, a):
        j = a["j"]
        if not self.presente[j] or self.mostra_objeto(j) and a["a"] not in ("ir", "gritar", "sair"):
            return False
        return getattr(self, "a_" + a["a"])(j, a)

    # ---- correr ----
    def proximo(self, i):
        ts = [self.travagem, self.aviso, self.fecho]
        if i < len(self.caso["acoes"]):
            ts.append(self.caso["acoes"][i]["t"])
        ts += [x[1] for x in self.abrindo if x]
        for c, camp in enumerate(self.camp):
            ts.append(camp["hora"])
            if camp["ativa"]:
                ts.append(camp["limite"])
                ts += [fim for fim, _ in self.fim_do_servico(c)]
        # "> self.t": tudo o que era deste instante já foi tratado.
        return min(t for t in ts if t > self.t)

    def instante(self, i):
        """Trata tudo o que acontece em self.t; devolve o índice da ação seguinte."""
        if self.t == self.fecho:
            m = self.selada = self.caso["mala_aviso"]
            for j in range(self.n):
                if self.aberta[j] == m or (self.abrindo[j] and self.abrindo[j][0] == m):
                    self.larga_mala(j)
        for j in range(self.n):
            if self.abrindo[j] and self.abrindo[j][1] == self.t:
                self.aberta[j], self.abrindo[j] = self.abrindo[j][0], None
        self.acaba_servicos()
        self.queixas()
        self.toca()
        acoes = self.caso["acoes"]
        while i < len(acoes) and acoes[i]["t"] == self.t:
            self.aceites[i] = self.age(acoes[i])
            i += 1
        return i

    def corre(self):
        self.aceites = [False] * len(self.caso["acoes"])
        self.t = -1
        i = 0
        while (t := self.proximo(i)) < self.travagem:
            self.t = t
            i = self.instante(i)
        return self.resposta()

    def resposta(self):
        n, L = self.n, self.L
        onde = [None] * n
        for m, objs in enumerate(self.malas):
            for o in objs:
                onde[o] = f"mala {m}"
        for j, o in enumerate(self.leva):
            if o is not None:
                f = self.a_vista_ate[j]
                mostra = f is not None and (self.travagem < f or
                                            self.travagem == f and L["travagem_no_fim_dos_3s"] == "mao")
                sitio = "tampa" if self.na_tampa[j] else "mao" if self.grande[o] or mostra else "casaco"
                onde[o] = f"{sitio} {j}"
        dobro = 2 if self.caso["ultima"] else 1
        gorjetas = [min(g, 2) * dobro if self.presente[j] else 0 for j, g in enumerate(self.gorjetas)]
        return {
            "aceites": self.aceites,
            "campainhas": [{"toca": c["toca"], "servida": c["servida"], "por": c["por"],
                            "queixa": c["queixa"]} for c in self.camp],
            "gorjetas": gorjetas,
            "barulho_aviso": self.conta["aviso"],
            "barulho_travagem": self.conta["travagem"],
            "onde": onde,
            "tabuleiro": [x or "nada" for x in self.tab],
            "apanhados": [j for j in range(n) if self.leva[j] is not None],
        }


def corre(caso: dict, **leituras) -> dict:
    assert not set(leituras) - set(LEITURAS), leituras
    return Ronda(caso, {**LEITURAS, **leituras}).corre()


def main(entrada, saida):
    with open(entrada, encoding="utf-8") as f, open(saida, "w", encoding="utf-8", newline="\n") as g:
        for linha in f:
            if linha.strip():
                g.write(json.dumps(corre(json.loads(linha)), ensure_ascii=False) + "\n")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
