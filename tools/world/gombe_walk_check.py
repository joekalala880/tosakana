import json,math,os,collections,time
t0=time.time()
d=json.load(open(os.path.expanduser("~/Tosakana/Assets/Data/OSM/kinshasa_gombe.json")))
W=dict(trunk=22,motorway=22,primary=17,secondary=13,tertiary=10,residential=7.5,unclassified=7.5,living_street=7.5,service=5)
RK=dict(trunk=4,primary=3,secondary=2,tertiary=1); la0,lo0=-4.31,15.3
def xy(g): return ((g["lon"]-lo0)*111320*math.cos(math.radians(la0)),(g["lat"]-la0)*110575)
roads=[]
for e in d["elements"]:
    if e["type"]!="way" or "geometry" not in e or "tags" not in e: continue
    k=e["tags"].get("highway"); 
    if k not in W: continue
    p=[xy(g) for g in e["geometry"]]
    if len(p)>1: roads.append((p,W[k],RK.get(k,0),e["tags"].get("name","")))
cnt=collections.Counter(); wid={}
for p,w,r,n in roads:
    for i,q in enumerate(p):
        k=(round(q[0]*10),round(q[1]*10)); cnt[k]+=1 if i in(0,len(p)-1) else 2; wid[k]=max(wid.get(k,0),w)
J=collections.defaultdict(list)
for k,c in cnt.items():
    if c>=3: J[(int(k[0]//500),int(k[1]//500))].append((k[0]/10,k[1]/10,wid[k]/2+4.5))
def nj(x,z):
    a,b=int(x//50),int(z//50)
    return any((x-j[0])**2+(z-j[1])**2<j[2]**2 for i in(-1,0,1) for l in(-1,0,1) for j in J.get((a+i,b+l),()))
H=collections.defaultdict(list)
for ri,(p,w,r,n) in enumerate(roads):
    for a,b in zip(p,p[1:]):
        m=max(1,math.ceil(math.dist(a,b)/10))
        for k in range(m):
            s=[a[0]+(b[0]-a[0])*k/m,a[1]+(b[1]-a[1])*k/m,a[0]+(b[0]-a[0])*(k+1)/m,a[1]+(b[1]-a[1])*(k+1)/m,w/2,ri]
            H[(int((s[0]+s[2])/2//20),int((s[1]+s[3])/2//20))].append(s)
def on(ri,x,z,mg):
    a,b=int(x//20),int(z//20)
    for i in(-1,0,1):
        for l in(-1,0,1):
            for s in H.get((a+i,b+l),()):
                if s[5]==ri: continue
                dx,dz=s[2]-s[0],s[3]-s[1]; L=dx*dx+dz*dz; t=max(0,min(1,((x-s[0])*dx+(z-s[1])*dz)/L)) if L>1e-6 else 0
                if (x-s[0]-t*dx)**2+(z-s[1]-t*dz)**2<(s[4]+mg)**2: return True
    return False
tot=bad=palm=pbad=0; by=collections.Counter()
for ri,(p,w,r,n) in enumerate(roads):
    pts=[]; 
    for a,b in zip(p,p[1:]):
        m=max(1,round(math.dist(a,b)/2)); pts+=[(a[0]+(b[0]-a[0])*k/m,a[1]+(b[1]-a[1])*k/m) for k in range(m)]
    pts.append(p[-1]); sw=4.5 if r>=2 else 3.5 if r==1 else 2.5
    for i,q in enumerate(pts):
        if nj(*q): continue
        A,B=pts[max(0,i-1)],pts[min(len(pts)-1,i+1)]; l=math.dist(A,B) or 1; sx,sz=-(B[1]-A[1])/l,(B[0]-A[0])/l
        for s in(1,-1):
            tot+=2
            if any(on(ri,q[0]+sx*s*o,q[1]+sz*s*o,-.2) for o in (w/2+.3+(sw-.3)*k/3 for k in range(4))): bad+=2; by[n or "(no name)"]+=2
        if r>=2 and i>=4 and i<len(pts)-4 and (i-4)%16==0:
            s=1 if (i//16)%2==0 else -1; o=w/2+sw-1; palm+=1
            pbad+=on(ri,q[0]+sx*s*o,q[1]+sz*s*o,0)
print(f"roads {len(roads)}; sidewalk {tot/1000:.1f} km, on another road's lanes {bad/1000:.1f} km ({100*bad/tot:.1f}%); palms {palm}, in a lane {pbad} ({100*pbad/max(1,palm):.0f}%)")
for n,m in by.most_common(8): print(f"  {m/1000:5.2f} km  {n}")
print("%.0f s"%(time.time()-t0))
