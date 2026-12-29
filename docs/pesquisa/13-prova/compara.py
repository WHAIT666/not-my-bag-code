"""Compara versoes das regras. Uso: python -X utf8 compara.py PASTA INICIO:FIM impl_a.py impl_b.py ..."""
import sys,json,collections,importlib.util,copy
sys.path.insert(0,sys.argv[1]); from gera import cenario
def carrega(f):
    sp=importlib.util.spec_from_file_location(f.replace("\\","/").split("/")[-1][:-3],f); m=importlib.util.module_from_spec(sp); sp.loader.exec_module(m); return m.ronda
V={f.replace("\\","/").split("/")[-1][5:-3]:carrega(f) for f in sys.argv[3:]}
I,N=([0]+[int(x) for x in sys.argv[2].split(':')])[-2:]; dif=collections.Counter(); ex={}; mal=0; stat=collections.Counter()
for sd in range(I,N):
    c=cenario(sd); R={}
    for k,f in V.items():
        d=copy.deepcopy(c)
        try: R[k]=f(d)
        except Exception as e: R[k]={"erro":repr(e)}
        if d!=c: stat["mutou "+k]+=1
    ks=list(R); a=R[ks[0]]
    if "erro" not in a:
        assert set(a["final"])==set(c["order"]); stat["julg"]+=len(a["trials"]); stat["saidas"]+=any(e["type"]=="leave" for e in c["events"]); stat["presos"]+=any(x[0]=="h" for x in a["final"].values()); stat["porjulgar"]+=bool(a["untried"])
        assert all(sum(x==f"bag:{p}" for x in a["final"].values())<=3+sum(1 for e in c['events'] if e['type']=='leave')+0*(any(e["type"]=="leave" for e in c["events"])) for p in c["players"])
    d=False
    for k in ks[1:]:
        for campo in set(a)|set(R[k]):
            if a.get(campo)!=R[k].get(campo): dif[(k,campo)]+=1; ex.setdefault((k,campo),[]).append(sd); d=True
    mal+=d
print(f"{N-I} rondas, {mal} com alguma diferenca", dict(stat))
for k,v in dif.most_common(): print(k,v,"ex.",ex[k][:4])
