"""Terceira versao, escrita por quem fez o texto. Uma ronda, tal como MECANICAS.md a descreve."""
LOUD={"shout","laugh","whistle","knock"}; VAL={"P":2,"G":4}; MUL={"P":2,"G":3}
def _sorteia(cands,w,u):
    t=sum(w); a=0
    for c,x in zip(cands,w):
        a+=x
        if a/t>u: return c
    return cands[-1]
def ronda(s):
    P=list(s["players"]); n=len(P); ob={o["id"]:dict(o,dono=k) for k,o in s["objects"].items()}
    onde={i:("bag",o["dono"]) for i,o in ob.items()}; mao={p:None for p in P}; ab={p:None for p in P}; saiu=set()
    sujo=set(); gasto={p:0 for p in P}; ult={p:None for p in P}; antes={}; depois={}
    ck=s["clock"]; tn=ck["notice"]; ts=round(tn+15,6); aviso=None; fechado=False; regra=s.get("noise_rule",True); rooms=s["rooms"]
    dentro=lambda b:[i for i,(a,x) in onde.items() if a=="bag" and x==b]
    escuro=lambda t:ck["tunnel"]<=t<round(ck["tunnel"]+8,6); com_malas=set(rooms.values())
    def suja_abre(p,b):
        if any(ob[i]["trait"]=="sujo" for i in dentro(b)): sujo.add(p)
    def ponto(room,t):
        d=antes if t<tn else depois; d[room]=d.get(room,0)+1
    def tick(t):
        nonlocal aviso,fechado
        for tt,q in sorted((v["pronto"],q) for q,v in ab.items() if v and not v["ok"]):
            if tt<=t and tt<ck["brake"] and not(aviso==ab[q]["bag"] and tt>=ts): ab[q]["ok"]=True; suja_abre(q,ab[q]["bag"])
        if aviso is None and t>=tn: aviso=_sorteia(P,[1+(antes.get(rooms[p],0)/2 if regra else 0) for p in P],s["draws"]["notice"])
        if not fechado and t>=ts:
            fechado=True
            for q in P:
                if ab[q] and ab[q]["bag"]==aviso: ab[q]=None
    for e in s["events"]:
        t=e["t"]; tick(tn) if t>=tn else None; tick(ts) if t>=ts else None; tick(t); k=e["type"]; p=e.get("p")
        if k!="ring" and (p not in mao or p in saiu): continue
        if k=="open":
            if e["bag"] in mao and not(ab[p] and ab[p]["bag"]==e["bag"]) and not(fechado and e["bag"]==aviso): ab[p]={"bag":e["bag"],"pronto":round(t+2,6),"ok":False}
        elif k=="close": ab[p]=None
        elif k=="take":
            i=e["obj"]
            if ab[p] and ab[p]["ok"] and mao[p] is None and onde.get(i)==("bag",ab[p]["bag"]):
                onde[i]=("held",p); mao[p]=i
                if ob[i]["trait"]=="sujo": sujo.add(p)
        elif k=="put":
            if ab[p] and ab[p]["ok"] and mao[p] and len(dentro(ab[p]["bag"]))<3:
                onde[mao[p]]=("bag",ab[p]["bag"])
                mao[p]=None
        elif k=="pass":
            q=e["to"]
            if e.get("accept") and mao[p] and q in mao and q!=p and q not in saiu and mao[q] is None:
                i=mao[p]; mao[p]=None; mao[q]=i; onde[i]=("held",q)
                if ob[i]["trait"]=="sujo": sujo.add(q)
        elif k=="noise":
            if regra and e["kind"] in LOUD and e["room"] in com_malas and not escuro(t) and gasto[p]<4 and (ult[p] is None or round(t-ult[p],6)>=5):
                gasto[p]+=1; ult[p]=t; ponto(e["room"],t)
        elif k=="ring":
            if regra and e["room"] in com_malas and not escuro(t) and e["obj"] in ob and ob[e["obj"]]["trait"]=="barulhento": ponto(e["room"],t)
        elif k=="leave":
            saiu.add(p); ab[p]=None
            if mao[p]: onde[mao[p]]=("bag",p); mao[p]=None
    tick(tn); tick(ts); tick(ck["brake"])
    aberta=[aviso]; quer=3 if n==6 else 2; dr=list(s["draws"]["brake"]); presos=[i for i,(a,_) in onde.items() if a=="held"]
    while len(aberta)<n and (len(aberta)<quer or not(presos or any(dentro(b) for b in aberta))):
        c=[p for p in P if p not in aberta]; aberta.append(_sorteia(c,[1+(depois.get(rooms[p],0)/2 if regra else 0) for p in c],dr.pop(0) if dr else 0))
    ach=[i for i,(a,x) in onde.items() if a=="held" or x in aberta]
    ach.sort(key=lambda i:(-VAL[ob[i]["size"]],s["order"].get(i,0),i))
    co={p:0 for p in P}; mult=2 if s["station"]==s["stations"] else 1; tr=[]
    for i,o in ob.items():
        if i not in ach: co[o["dono"]]+=VAL[o["size"]]
    for i in ach[:3]:
        d=ob[i]["dono"]; v={p:x for p,x in (s["votes"].get(i) or {}).items() if p in co and p not in saiu and x in co and x!=p}
        conta={p:x for p,x in v.items() if not(n>=4 and p==d)}; c={}
        for x in conta.values(): c[x]=c.get(x,0)+1
        r=None
        if len(conta)>=2:
            m=max(c.values()); top=[x for x in c if c[x]==m]; r=top[0] if len(top)==1 else None
        for p,x in conta.items(): co[p]+=x==d
        if r==d: co[d]-=MUL[ob[i]["size"]]
        elif r is not None:
            co[r]-=1; co[d]+=1
            for p,x in conta.items(): co[p]-=(x==r and p!=d)
        tr.append({"obj":i,"against":onde[i][1],"convicted":r})
    return {"spent":gasto,"points_before":antes,"points_after":depois,"notice_bag":aviso,"opened":aberta,"final":{i:f"{a}:{x}" for i,(a,x) in onde.items()},
            "trials":tr,"untried":sorted(ach[3:]),"stained":sorted(sujo),"coins":{p:0 if p in saiu else co[p]*mult for p in P}}
