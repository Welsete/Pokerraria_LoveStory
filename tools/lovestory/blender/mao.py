# A mao de luva que segura a pena. Cada parte e um tubo que segue os ossos, com o raio que muda ao longo dele: assim a
# malha fica regular e o traco sai liso. Cada dedo e uma peca separada, para o traco separar um do outro. Em metros.
import numpy as np

def v(p): return np.array(p[:],np.float64)
def nrm(a): return a/np.linalg.norm(a)

def smooth(P,n=80,rounds=3):
    """A linha que passa perto dos pontos, sem quina, com n pontos a distancias iguais."""
    P=[np.array(p,float) for p in P]
    for _ in range(rounds):
        Q=[P[0]]
        for a,b in zip(P,P[1:]): Q+=[a*0.75+b*0.25,a*0.25+b*0.75]
        P=Q+[P[-1]]
    P=np.array(P); d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; t=np.linspace(0,d[-1],n)
    return np.stack([np.interp(t,d,P[:,j]) for j in range(3)],1)

def loft(C,ru,rw,u0,n=30,square=2.0):
    """Um tubo em volta da linha C: ru e o raio na direcao de u0 (levada ao longo da linha) e rw o da outra."""
    m=len(C); D=np.gradient(C,axis=0); D/=np.linalg.norm(D,axis=1)[:,None]; u=np.array(u0,float); vs=[]
    for j in range(m):
        u=nrm(u-(u@D[j])*D[j]); w=np.cross(D[j],u); a=np.arange(n)/n*2*np.pi
        ca,sa=np.cos(a),np.sin(a); e=2/square; x=np.sign(ca)*np.abs(ca)**e; y=np.sign(sa)*np.abs(sa)**e
        vs.append(C[j]+np.outer(x*ru[j],u)+np.outer(y*rw[j],w))
    vs=np.concatenate(vs+[C[:1],C[-1:]]); k=m*n
    f=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(m-1) for i in range(n)]
    f+=[(k,(i+1)%n,i) for i in range(n)]+[(k+1,(m-1)*n+i,(m-1)*n+(i+1)%n) for i in range(n)]
    return vs,f

def finger(P,r0,r1,u0,joints=(),n=90,tip=0.9):
    """Um dedo: mais fino para a ponta, com as juntas um pouco mais grossas e a ponta redonda."""
    C=smooth(P,n,3); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C,axis=0),axis=1))]; t=L/L[-1]; r=r0+(r1-r0)*t
    for c,h in joints: r*=1+h*np.exp(-((t-c)/0.09)**2)
    end=np.clip((L[-1]-L)/(r1*tip),0,1); r*=np.sqrt(np.clip(1-(1-end)**2,0.0004,1)); return loft(C,r,r,u0)

def bend(a,t,l1,l2,hint):
    """O meio de um dedo que vai de a ate t, dobrado para o lado de hint."""
    d=t-a; D=min(np.linalg.norm(d),(l1+l2)*0.999); u=nrm(d); x=(l1*l1-l2*l2+D*D)/(2*D); h=np.sqrt(max(0,l1*l1-x*x)); w=hint-(hint@u)*u; return a+u*x+nrm(w)*h

def build(wr,dd,tip,qd,k=1.23,turn=(0,-0.74,0.67),palm=0.062,start=0.003):
    wr,dd,tip,qd=map(v,(wr,dd,tip,qd)); qd=nrm(qd); f=nrm(dd+np.array([0,0,-0.10])); n=np.array(turn,float); n=nrm(n-(n@f)*f); i=np.cross(n,f)
    W=wr+f*start+np.array([0,0,0.004]); K=W+f*palm*k
    Ki=K+i*0.0265*k+f*0.002*k; Km=K+i*0.0090*k+f*0.006*k+n*0.0015; Kr=K-i*0.0085*k+f*0.002*k+n*0.0005; Kp=K-i*0.0250*k-f*0.007*k-n*0.0025
    out={}; pin=tip+qd*0.030
    # costas da mao: do pulso aos nos dos dedos, abrindo
    s=np.linspace(-0.75,1.08,46); C=np.array([W+f*palm*k*q-n*0.004*k*max(0,q) for q in s])
    def key(q,K_): return np.interp(q,[a for a,_ in K_],[b for _,b in K_])
    wide=np.array([key(q,((-0.75,0.0270),(-0.1,0.0265),(0.12,0.0275),(0.45,0.0345),(0.8,0.0385),(0.98,0.0375),(1.04,0.0320),(1.08,0.0150))) for q in s])*k
    deep=np.array([key(q,((-0.75,0.0215),(-0.1,0.0205),(0.12,0.0205),(0.45,0.0195),(0.8,0.0165),(0.98,0.0135),(1.04,0.0100),(1.08,0.0040))) for q in s])*k
    ker=np.array([1,2,3,2,1])/9; wide=np.convolve(np.pad(wide,2,'edge'),ker,'valid'); deep=np.convolve(np.pad(deep,2,'edge'),ker,'valid')
    out['costas']=loft(C,wide,deep,i,44,2.35)
    def skin(q,x,up=0.0):
        """Um ponto na pele das costas da mao: q do pulso (0) aos nos (1), x de -1 (minimo) a 1 (indicador)."""
        j=np.interp(q,s,np.arange(len(s))); c=np.array([np.interp(j,np.arange(len(s)),C[:,z]) for z in range(3)]); a,b=np.interp(q,s,wide),np.interp(q,s,deep)
        return c+i*x*a+n*(b*(1-abs(x)**2.35)**(1/2.35)+up)
    side=nrm(np.cross(qd,n)); front=nrm(n-(n@qd)*qd)
    back=lambda A,q: A-f*q*k-n*0.004*k
    # indicador: por cima, com a ponta na pena, do lado de quem olha
    ti=pin+front*0.0085*k+f*0.0035*k; m=bend(Ki,ti,0.047*k,0.046*k,n*0.55+i*0.75+f*0.35); e=m+(ti-m)*0.55+(n*0.4+f*0.8)*0.0045*k
    out['indicador']=finger([back(Ki,0.016),Ki,m,m+(e-m)*0.35,e,ti],0.0122*k,0.0092*k,n,((0.18,0.04),(0.55,0.03)))
    # medio: logo atras, com a pena apoiada nele
    t2=tip+qd*0.014-f*0.007*k+front*0.002; m=bend(Km,t2,0.050*k,0.047*k,n*0.75+f*0.65); e=m+(t2-m)*0.55+(n*0.4+f*0.8)*0.004*k
    out['medio']=finger([back(Km,0.016),Km,m,m+(e-m)*0.35,e,t2],0.0124*k,0.0094*k,n,((0.18,0.04),(0.55,0.03)))
    # anelar e minimo: fechados, apoiados no papel
    def curl(A,ls,angs,r0,r1,name):
        p=[back(A,0.014),A]; a=0
        for l,g in zip(ls,angs): a+=np.radians(g); p.append(p[-1]+(f*np.cos(a)-n*np.sin(a))*l*k)
        out[name]=finger(p,r0*k,r1*k,n,((0.15,0.06),(0.5,0.06)))
    curl(Kr,(0.041,0.027,0.020),(30,78,45),0.0120,0.0092,'anelar'); curl(Kp,(0.034,0.022,0.017),(30,78,45),0.0108,0.0082,'minimo')
    # polegar: sai do lado do pulso e aperta a pena do outro lado
    Tb=W+f*0.012*k+i*0.020*k-n*0.004*k; Tm=Tb+f*0.034*k+i*0.017*k-n*0.004*k; tt=pin-front*0.0085*k+qd*0.006; m=bend(Tm,tt,0.034*k,0.034*k,i*1.0+f*0.1+n*0.2)
    out['polegar']=finger([Tb-f*0.010*k-i*0.006*k,Tb,Tm,m,m+(tt-m)*0.55+i*0.002*k,tt],0.0150*k,0.0102*k,n,((0.40,0.05),(0.72,0.05)))
    # as tres costuras das costas, o cano da luva (que entra na manga) e a correia
    for j,(x0,x1) in enumerate(((0.44,0.34),(0.02,0.02),(-0.42,-0.30))):
        L=np.array([skin(q,x0+(x1-x0)*(0.86-q)/0.42,-0.0002) for q in np.linspace(0.86,0.44,24)]); out[f'costura{j}']=loft(L,np.full(24,0.0009*k),np.full(24,0.0009*k),n,8)
    q=np.linspace(0,1,16); C2=np.array([W+f*(0.004-0.062*a) for a in q]); r=0.0262+0.021*q**1.5; out['cano']=loft(C2,r*1.18*k,r*k,i,44,2.1)
    lap=np.linspace(0,2*np.pi,61); rim=C2[-1]; out['correia']=loft(np.array([W+f*(0.009-0.010*a) for a in np.linspace(0,1,8)]),np.array([0.0300,0.0322,0.0326,0.0326,0.0326,0.0326,0.0322,0.0300])*k,np.array([0.0242,0.0262,0.0266,0.0266,0.0266,0.0266,0.0262,0.0242])*k,i,44,2.2)
    a=np.radians(-28); return out,dict(W=W,f=f,n=n,i=i,K=K,k=k,button=W+f*0.004+i*0.0326*k*np.sin(a)+n*0.0266*k*np.cos(a),out=nrm(i*np.sin(a)+n*np.cos(a)))
