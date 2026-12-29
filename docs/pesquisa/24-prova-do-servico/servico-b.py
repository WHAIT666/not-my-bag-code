"""Serviço de bordo de "Not My Bag", programado só a partir de MECANICAS.md e formato.md
(segunda passagem: regras 7, 31, 32, 34 a 41 e 44 esclarecidas, mais os "Acertos ao formato").

Uso: python servico.py casos.jsonl saida.jsonl

Ordem dentro do mesmo instante (regra 44): relógio da estação, malas que ficam abertas e
serviços que acabam, queixas, campainhas que tocam, ações pela ordem da lista.

Os "E" remetem para duvidas2.md: o que o texto ainda não decide. São opções em BASE para
se poder medir quantos casos mudam (medir_duvidas.py).
"""
import json
import sys

FECHO = 15000
TUNEL = 8000
ABRIR = 2000
QUEIXA = 15000
DURACAO = {"sopa": 2000, "janela": 4000, "dois": 3000}
ESPERA_BARULHO = 5000
MAX_BARULHO = 4
ESPERA_TAMPA = 5000
MAX_GORJETAS = 2
LUGARES_MALA = 3
BALCAO = 6
MOSTRA = 3000

BASE = {
    "queixa_no_tunel": "adia",          # E1: adia | no_instante (15 s feitos quando o túnel começa)
    "objeto_tira_os_outros": False,     # E2: servir um objeto desfaz o serviço de quem servia a mesma sopa
    "mostra_inclui_fim": False,         # E3: no instante em que os 3 s da regra 41 acabam, ainda está preso
    "mostra_acaba_na_travagem": False,  # E3: se os 3 s acabam no instante da travagem, já está no casaco
    "encher_recomeca_tampa": False,     # E4: encher um vazio ao balcão conta como tabuleiro novo
}


class Jogador:
    def __init__(self, sala):
        self.sala = sala
        self.saiu = False
        self.leva = None            # objeto que leva, esteja onde estiver
        self.tab = None             # None | "sopa" | "vazio" | "objeto"
        self.mala = None            # mala aberta ou a abrir
        self.abre_em = None         # instante em que abre; None se já está aberta
        self.serve = None           # índice da campainha que está a servir
        self.ordem = 0              # ordem por que começou a servir
        self.acaba = None           # instante em que acaba; None se espera pelo par
        self.ultimo_barulho = None
        self.pontos = 0
        self.gorjetas = 0
        self.mostra_ate = None      # regra 41: até quando o objeto servido fica à vista na mão
        self.levantado = None       # última vez que lhe levantaram a tampa


class Estacao:
    def __init__(self, caso, op):
        self.c, self.op = caso, op
        self.n = caso["n"]
        self.js = [Jogador(s) for s in caso["casa"]]
        self.malas = [{i} for i in range(self.n)]
        self.trav = caso["travagem"]
        self.aviso = caso["aviso"]
        self.fecho = caso["aviso"] + FECHO
        self.t0 = caso["tunel"]
        self.t1 = caso["tunel"] + TUNEL
        self.selada = None
        self.com_malas = set(caso["casa"])
        self.barulho = {"aviso": [0] * 6, "travagem": [0] * 6}
        self.max_tab = 2 if self.n <= 4 else 3
        self.seq = 0
        self.camp = [{"t": self.t1 if self.no_tunel(b["t"]) else b["t"], "sala": b["sala"],
                      "tipo": b["tipo"], "toca": None, "servida": None, "por": [],
                      "queixa": None, "prazo": None, "viva": False}
                     for b in caso["campainhas"]]

    # ---------- utilidades ----------
    def no_tunel(self, t):
        return self.t0 <= t < self.t1                                   # regra 2

    def prazo(self, toca):
        """Instante da queixa: 15 s fora do túnel (regra 36)."""
        fim = toca + QUEIXA
        passa = fim >= self.t0 if self.op["queixa_no_tunel"] == "adia" else fim > self.t0
        return fim + TUNEL if toca < self.t0 and passa else fim

    def ponto(self, t, sala):
        """Dá 1 ponto à sala se o barulho contar ali e agora."""
        if not self.c["regra_barulho"] or sala not in self.com_malas or self.no_tunel(t):
            return False
        self.barulho["aviso" if t < self.aviso else "travagem"][sala] += 1    # regra 10
        return True

    def grito(self, t, p):
        """Só gasta pontos e reinicia a espera se contar (regra 9)."""
        if p.pontos >= MAX_BARULHO:
            return
        if p.ultimo_barulho is not None and t - p.ultimo_barulho < ESPERA_BARULHO:
            return
        if self.ponto(t, p.sala):
            p.pontos += 1
            p.ultimo_barulho = t

    def fecha_mala(self, p):
        p.mala = p.abre_em = None

    def larga_tabuleiro(self, p):
        p.tab = None
        p.levantado = None                                              # regra 40

    def servidores(self, b):
        """Quem está a servir a campainha b, por ordem de começo."""
        return sorted((p for p in self.js if p.serve == b), key=lambda p: p.ordem)

    def para_servico(self, p):
        b, p.serve, p.acaba = p.serve, None, None
        if b is not None and self.camp[b]["tipo"] == "dois":
            self.junta_par(b)

    def junta_par(self, b):
        """Os 3 s contam desde que estão os dois, e recomeçam se um largar (regra 34)."""
        quem = self.servidores(b)
        for q in quem:
            q.acaba = self.agora + DURACAO["dois"] if len(quem) == 2 else None

    def acaba_campainha(self, i):
        self.camp[i]["viva"] = False
        for p in self.servidores(i):
            p.serve = p.acaba = None

    # ---------- acontecimentos automáticos ----------
    def relogio(self, t):
        if t == self.fecho:
            self.selada = self.c["mala_aviso"]
            for p in self.js:
                if p.mala == self.selada:
                    self.fecha_mala(p)

    def queixas(self, t):
        for i, b in enumerate(self.camp):
            if b["viva"] and b["prazo"] <= t:                           # regra 36
                b["queixa"] = t
                self.ponto(t, b["sala"])
                self.acaba_campainha(i)

    def toques(self, t):
        for b in self.camp:
            if b["toca"] is None and b["t"] <= t:
                b["toca"], b["viva"], b["prazo"] = t, True, self.prazo(t)

    def malas_abrem(self, t):
        for p in self.js:
            if p.abre_em is not None and p.abre_em <= t:
                p.abre_em = None
            if p.mostra_ate is not None and (p.mostra_ate < t or p.mostra_ate == t and not self.op["mostra_inclui_fim"]):
                p.mostra_ate = None     # um pequeno volta para o casaco

    def servicos_acabam(self, t):
        for p in sorted(self.js, key=lambda p: p.ordem):
            if p.serve is not None and p.acaba is not None and p.acaba <= t:
                self.conclui(t, p)

    def conclui(self, t, p):
        i = p.serve
        b = self.camp[i]
        if b["tipo"] == "sopa":
            serviu_objeto = p.tab == "objeto"
            self.larga_tabuleiro(p)                                     # regra 37: volta sozinho
            if serviu_objeto:                                           # regra 41: a campainha continua
                self.grito(t, p)
                p.mostra_ate = t + MOSTRA
                for q in self.servidores(i) if self.op["objeto_tira_os_outros"] else [p]:
                    self.para_servico(q)
                return
        quem = self.servidores(i) if b["tipo"] == "dois" else [p]
        b["servida"] = t
        b["por"] = sorted(self.js.index(q) for q in quem)
        for q in quem:
            q.gorjetas = min(MAX_GORJETAS, q.gorjetas + 1)              # regra 35
        self.acaba_campainha(i)

    # ---------- ações: devolvem True se tiveram efeito ----------
    def age(self, t, a):
        p = self.js[a["j"]]
        if p.saiu or p.mostra_ate is not None and a["a"] not in ("ir", "gritar", "sair"):
            return False
        return getattr(self, "a_" + a["a"])(t, p, a)

    def a_ir(self, t, p, a):
        self.fecha_mala(p)                                              # regra 22
        self.para_servico(p)                                            # regra 34
        p.sala = a["sala"]
        return True

    def a_abrir(self, t, p, a):
        m = a["mala"]
        if self.c["casa"][m] != p.sala or m == self.selada or m == p.mala:
            return False
        self.para_servico(p)                                            # regra 34
        p.mala, p.abre_em = m, t + ABRIR
        return True

    def a_fechar(self, t, p, a):
        if p.mala is None:
            return False
        self.fecha_mala(p)
        return True

    def a_tirar(self, t, p, a):
        o = a["obj"]
        if p.mala is None or p.abre_em is not None or p.leva is not None or o not in self.malas[p.mala]:
            return False
        if p.tab and self.c["grande"][o]:                               # regra 38
            p.tab = "objeto"
        self.malas[p.mala].remove(o)
        p.leva = o
        return True

    def a_meter(self, t, p, a):
        if p.mala is None or p.abre_em is not None or p.leva is None or len(self.malas[p.mala]) >= LUGARES_MALA:
            return False
        if p.tab == "objeto":
            p.tab = "vazio"                                             # diretamente da tampa
        self.malas[p.mala].add(p.leva)
        p.leva = None
        return True

    def a_tabuleiro(self, t, p, a):
        if p.sala != BALCAO or p.tab in ("sopa", "objeto"):
            return False
        if p.tab == "vazio":
            if self.op["encher_recomeca_tampa"]:
                p.levantado = None
        elif sum(q.tab is not None for q in self.js) >= self.max_tab:
            return False
        p.tab = "sopa"
        if p.leva is not None and self.c["grande"][p.leva]:             # regra 38
            p.tab = "objeto"
        return True

    def a_devolver(self, t, p, a):
        if p.sala != BALCAO or p.tab in (None, "objeto"):
            return False
        self.larga_tabuleiro(p)
        return True

    def a_tapar(self, t, p, a):
        if p.leva is None or p.tab in (None, "objeto"):
            return False
        self.para_servico(p)                                            # regra 34
        p.tab = "objeto"
        return True

    def a_destapar(self, t, p, a):
        if p.tab != "objeto" or self.c["grande"][p.leva]:               # regra 38
            return False
        self.para_servico(p)                                            # regra 34
        p.tab = "vazio"
        return True

    def pode_servir(self, i, p):
        tipo = self.camp[i]["tipo"]
        if tipo == "sopa":
            return p.tab in ("sopa", "objeto")
        return tipo == "janela" or len(self.servidores(i)) < 2

    def a_servir(self, t, p, a):
        if p.serve is not None or p.mala is not None:
            return False
        vivas = [i for i, b in enumerate(self.camp) if b["viva"] and b["sala"] == p.sala and self.pode_servir(i, p)]
        if not vivas:
            return False
        i = vivas[0]                    # pela regra 31 nunca há duas
        self.seq += 1
        p.serve, p.ordem = i, self.seq
        if self.camp[i]["tipo"] == "dois":
            self.junta_par(i)
        else:
            p.acaba = t + DURACAO[self.camp[i]["tipo"]]
        return True

    def a_levantar(self, t, p, a):
        k = self.js[a["alvo"]]
        if k is p or k.saiu or k.tab is None or k.sala != p.sala or self.no_tunel(t):
            return False
        if k.levantado is not None and t - k.levantado < ESPERA_TAMPA:  # regra 40
            return False
        k.levantado = t
        self.para_servico(p)                                            # regra 34
        return True

    def a_gritar(self, t, p, a):
        self.grito(t, p)
        return True

    def a_sair(self, t, p, a):
        self.fecha_mala(p)
        self.para_servico(p)
        if p.leva is not None:
            self.malas[self.js.index(p)].add(p.leva)                    # mesmo selada ou cheia
            p.leva = None
        self.larga_tabuleiro(p)
        p.saiu = True
        return True

    # ---------- ciclo ----------
    def instantes(self, k):
        """Próximos instantes em que alguma coisa pode acontecer."""
        yield self.fecho
        acoes = self.c["acoes"]
        if k < len(acoes):
            yield acoes[k]["t"]
        for b in self.camp:
            if b["toca"] is None:
                yield b["t"]
            if b["viva"]:
                yield b["prazo"]
        for p in self.js:
            if p.abre_em is not None:
                yield p.abre_em
            if p.acaba is not None:
                yield p.acaba
            if p.mostra_ate is not None:
                yield p.mostra_ate

    def joga(self):
        acoes = self.c["acoes"]
        aceites = [False] * len(acoes)                                  # regra 3: da travagem em diante, nada
        k, self.agora = 0, -1
        while True:
            futuros = [x for x in self.instantes(k) if x > self.agora]
            if not futuros or min(futuros) >= self.trav:
                break
            t = self.agora = min(futuros)
            self.relogio(t)
            self.malas_abrem(t)
            self.servicos_acabam(t)
            self.queixas(t)
            self.toques(t)
            while k < len(acoes) and acoes[k]["t"] == t:
                aceites[k] = self.age(t, acoes[k])
                k += 1
        return self.resposta(aceites)

    def resposta(self, aceites):
        if self.op["mostra_acaba_na_travagem"]:
            self.malas_abrem(self.trav)
        onde = [None] * self.n
        for m, conteudo in enumerate(self.malas):
            for o in conteudo:
                onde[o] = f"mala {m}"
        for j, p in enumerate(self.js):
            if p.leva is not None:
                a_vista = self.c["grande"][p.leva] or p.mostra_ate is not None      # regra 41
                sitio = "tampa" if p.tab == "objeto" else "mao" if a_vista else "casaco"
                onde[p.leva] = f"{sitio} {j}"
        vezes = 2 if self.c["ultima"] else 1
        return {
            "aceites": aceites,
            "campainhas": [{x: b[x] for x in ("toca", "servida", "por", "queixa")} for b in self.camp],
            "gorjetas": [0 if p.saiu else p.gorjetas * vezes for p in self.js],
            "barulho_aviso": self.barulho["aviso"],
            "barulho_travagem": self.barulho["travagem"],
            "onde": onde,
            "tabuleiro": [p.tab or "nada" for p in self.js],
            "apanhados": [j for j, p in enumerate(self.js) if p.leva is not None],
        }


def corre(caso: dict, **opcoes) -> dict:
    return Estacao(caso, {**BASE, **opcoes}).joga()


def main(entrada, saida):
    with open(entrada, encoding="utf-8") as f, open(saida, "w", encoding="utf-8", newline="\n") as g:
        for linha in f:
            if linha.strip():
                g.write(json.dumps(corre(json.loads(linha)), ensure_ascii=False) + "\n")


if __name__ == "__main__":
    main(*sys.argv[1:3])
