import random
TR=[("queijo","P","cheiroso"),("garrafa","P","normal"),("tinteiro","P","sujo"),("balde","G","sujo"),("relogio","G","barulhento"),("galinha","G","vivo")]
def cenario(seed):
    r=random.Random(seed); n=r.choice((3,4,4,5,6)); P=list("ABCDEF"[:n]); salas=["C1","C2","C3","BG"]; r.shuffle(salas)
    rooms={p:salas[k] if k<4 else r.choice(salas) for k,p in enumerate(P)}
    ob={p:dict(zip(("id","size","trait"),x)) for p,x in zip(P,r.sample(TR,n))}
    t2=round(r.uniform(52,60),1); ck={"notice":round(r.uniform(25,35),1),"tunnel":t2,"brake":round(r.uniform(t2+10,85),1)}
    ids=[o["id"] for o in ob.values()]; ev=[]; b=r.uniform(4,14)
    for p in P:
        t=r.uniform(0,8)
        while t<ck["brake"]:
            alvo=r.choice(P); passo=[("open",dict(bag=alvo)),("take",dict(obj=r.choice(ids))),("put",{}),("close",{})]
            if r.random()<.3: passo.insert(2,("take",dict(obj=r.choice(ids))))
            if r.random()<.25: passo=[("pass",dict(to=r.choice(P),accept=r.random()<.8))]
            if r.random()<.3: passo=[("noise",dict(room=r.choice(salas+["COR","RES"]),kind=r.choice(("shout","whistle","knock","laugh","talk","step","whisper"))))]*r.choice((1,3,6))
            for k,x in passo:
                ev.append(dict(t=round(t,1),p=p,type=k,**x)); t+=r.choice((0,.5,1.9,2,2.1,3,5))
            t+=r.uniform(0,b)
        if r.random()<.06: ev.append(dict(t=round(r.uniform(0,ck["brake"]),1),p=p,type="leave"))
    for o in ob.values():
        if o["trait"]=="barulhento": ev+=[dict(t=float(x),type="ring",obj=o["id"],room=r.choice(salas)) for x in (20,40,60,80)]
    for k in("notice","tunnel"):
        if r.random()<.2: ev.append(dict(t=ck[k],p=r.choice(P),type="noise",room=r.choice(salas),kind="shout"))
    if r.random()<.3: ev.append(dict(t=round(ck["notice"]+r.choice((13,15)),1),p=r.choice(P),type="open",bag=r.choice(P)))
    # casos dificeis: abrir exatamente 2 s antes do fecho, barulho de 5 em 5 s, mala cheia, fim do tunel
    q=r.choice(P); x=round(ck["notice"]+13,1); ev.append(dict(t=x,p=q,type="open",bag=r.choice(P))) if r.random()<.4 else None
    if r.random()<.3:
        z=r.choice(salas); b0=round(r.uniform(0,60),1); ev+=[dict(t=round(b0+k*r.choice((4.9,5,5,5.1)),1),p=q,type="noise",room=z,kind="shout") for k in range(7)]
    if r.random()<.3: ev.append(dict(t=round(ck["tunnel"]+8,1),p=q,type="noise",room=r.choice(salas),kind="whistle"))
    if r.random()<.25:
        alvo=r.choice(P)
        for k,p in enumerate(P): b0=2+k*7; ev+=[dict(t=float(b0),p=p,type="open",bag=p),dict(t=b0+2.,p=p,type="take",obj=ob[p]["id"]),dict(t=b0+2.5,p=p,type="open",bag=alvo),dict(t=b0+4.5,p=p,type="put")]
    ev=[e for e in ev if e["t"]<ck["brake"]]; ev.sort(key=lambda e:e["t"])
    votes={i:{p:r.choice(P+[None]) if r.random()<.5 else r.choice(P) for p in P if r.random()<.93} for i in ids}
    return dict(players=P,station=r.choice((1,2,5)),stations=5,noise_rule=r.random()<.85,rooms=rooms,objects=ob,clock=ck,
        draws=dict(notice=r.random(),brake=[r.random() for _ in range(6)]),order={i:r.random() for i in ids},events=ev,votes=votes)
