#!/usr/bin/env python3
"""For each commune: the busiest built-up street (for StreetCheckTaker) and what StreetDensity will ask for there at 8 h, 13 h, 21 h, 2 h.
Same formulas as Assets/Scripts/World/StreetDensity.cs, read straight from the map tiles. No external modules."""
import struct,glob,json,math,os,re,collections,sys
W=os.path.expanduser('~/Tosakana_Data/work/tiles/target4250'); T=512.0
src=open(sys.argv[1]).read()
life={m[0]:tuple(float(x) for x in m[1:]) for m in re.findall(r'\{ "([^"]+)",\s*new Life\(([\d.]+)f, ([\d.]+)f, ([\d.]+)f\)',src)}
curve=lambda n:[float(x) for x in re.search(n+r'\s*=\s*\{([^}]*)\}',src)[1].replace('f','').split(',')]
CD,PD=curve('CarDay'),curve('PeopleDay')
def at(c,h):
    for i in range(2,len(c),2):
        if h<=c[i]: return c[i-1]+(c[i+1]-c[i-1])*(h-c[i-2])/(c[i]-c[i-2])
def late(h): return 1-max(0,min(1,(h-23.5)/.5))*.3 if h>=19 else .7-.6*h/4 if h<4 else 0
def read(p):
    b=open(p,'rb').read(); ver,ix,iz,size,hn=struct.unpack_from('<HiifH',b,4); o=20+hn*hn*2; cn=struct.unpack_from('<H',b,o)[0]; o+=2+cn*cn
    n=struct.unpack_from('<I',b,o)[0]; o+=4; R=[]
    for _ in range(n):
        c,f,l,w,nm,k=struct.unpack_from('<BBBfiH',b,o); o+=13; P=struct.unpack_from('<%df'%(2*k),b,o); o+=8*k; R.append((c,f,w,P))
    n=struct.unpack_from('<I',b,o)[0]; o+=4; B=[]
    for _ in range(n):
        kd,lv,h,k=struct.unpack_from('<BBfH',b,o); o+=8; P=struct.unpack_from('<%df'%(2*k),b,o); o+=8*k; B.append((lv,P))
    return ix,iz,R,B
def inside(r,x,y):
    c=False;j=len(r)-1
    for i in range(len(r)):
        if (r[i][1]>y)!=(r[j][1]>y) and x<(r[j][0]-r[i][0])*(y-r[i][1])/(r[j][1]-r[i][1])+r[i][0]: c=not c
        j=i
    return c
com=json.load(open(W+'/communes.json')); com=[c for c in com if c['name'] in life]
for c in com:
    xs=[p[0] for r in c['rings'] for p in r]; ys=[p[1] for r in c['rings'] for p in r]; c['box']=(min(xs),min(ys),max(xs),max(ys))
def commune(x,z):
    for c in com:
        a=c['box']
        if a[0]<=x<=a[2] and a[1]<=z<=a[3] and sum(inside(r,x,z) for r in c['rings'])%2: return c['name']
built=collections.defaultdict(float); road=collections.defaultdict(float); walk=collections.defaultdict(float); big=collections.defaultdict(list)
for p in glob.glob(W+'/t_*.bin'):
    if os.path.getsize(p)<13500: continue   # (nothing but ground)
    ix,iz,R,B=read(p); X,Z=ix*T,iz*T
    for lv,P in B:
        n=len(P)//2
        if n<3: continue
        a=sum(P[2*i-2]*P[2*i+1]-P[2*i]*P[2*i-1] for i in range(n)); k=(int((X+sum(P[::2])/n)//100),int((Z+sum(P[1::2])/n)//100)); built[k]+=abs(a)*.5*max(1,min(4,lv))/2600
    for c,f,w,P in R:
        if f&14: continue
        for i in range(0,len(P)-2,2):
            dx,dz=P[i+2]-P[i],P[i+3]-P[i+1]; d=math.hypot(dx,dz)
            if d<.1: continue
            m=max(1,int(d/10)); s=d/m
            for q in range(m):
                x,z=X+P[i]+dx*(q+.5)/m,Z+P[i+1]+dz*(q+.5)/m; k=(int(x//100),int(z//100))
                if 1<=c<=6: road[k]+=s*(1 if f&1 else 2)*(1 if c<=3 else .55 if c<=5 else .16)
                if 3<=c<=6 or c in(9,10): walk[k]+=s*(2 if c<9 else 1)*{3:1,4:.95,5:.85,6:.6,9:.9,10:.35}[c]
                if 3<=c<=6: big[k].append((c,x,z,math.degrees(math.atan2(dx,dz))))
def houses(k):
    s=sum(min(1,built.get((k[0]+a,k[1]+b),0))*(2 if a==b==0 else 1) for a in(-1,0,1) for b in(-1,0,1)); return .08+.92*min(1,s/5)
H={k:houses(k) for k in set(road)|set(walk)|set(big)}
def around(k):
    r=w=0
    for a in range(-3,4):
        for b in range(-3,4):
            d=a*a+b*b
            if d>10: continue
            q=(k[0]+a,k[1]+b); h=H.get(q,.08); r+=road.get(q,0)*(.45+.55*h)
            if d<=5: w+=walk.get(q,0)*h
    return r,w
best={}; cover=collections.defaultdict(list)
for k,l in big.items():
    r,w=around(k); n=commune((k[0]+.5)*100,(k[1]+.5)*100)
    if not n: continue
    main=min(l); score=min(80,r/45)/80+min(110,w/18)/110+(.4 if main[0]<=5 else 0)
    cover[n].append((r,w,H[k]))
    if n not in best or score>best[n][0]: best[n]=(score,main,r,w,H[k])
spots=[]
print('commune        busiest spot: houses | cars/people wanted at  8h     13h     21h     2h  | half of its streets have at least (8h)')
for n in sorted(life):
    if n not in best: print(n,'NO STREETS'); continue
    s,m,r,w,h=best[n]; P,C,N=life[n]
    def want(r,w,hh): return (min(84,min(80,r/45)*C*max(at(CD,hh),late(hh)*N*.45)),min(137,min(110,w/18)*P*max(at(PD,hh),late(hh)*N*.6)))
    v=[want(r,w,hh) for hh in(8,13,21,2)]; md=sorted(want(a,b,8) for a,b,c in cover[n])[len(cover[n])//2]
    print('%-14s %.2f | '%(n,h)+'  '.join('%3.0f/%3.0f'%x for x in v)+'  | %3.0f/%3.0f'%md)
    spots.append(dict(name=n,x=round(m[1],1),z=round(m[2],1),yaw=round(m[3],1)))
if len(sys.argv)>2: open(sys.argv[2],'w').write('\n'.join('%s|%s|%s|%s'%(s['name'],s['x'],s['z'],s['yaw']) for s in spots)); print(len(spots),'spots written')
