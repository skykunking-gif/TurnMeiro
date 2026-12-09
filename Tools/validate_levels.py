"""Levels.cs のコース（タートル）を Python で再現し、TrackBuilder.Validate と同じ重なり検査を行う。"""
import math, re, sys

def qmul(a, b):
    ax, ay, az, aw = a; bx, by, bz, bw = b
    return (aw*bx + ax*bw + ay*bz - az*by,
            aw*by - ax*bz + ay*bw + az*bx,
            aw*bz + ax*by - ay*bx + az*bw,
            aw*bw - ax*bx - ay*by - az*bz)

def aa(deg, axis):
    h = math.radians(deg) * 0.5; s = math.sin(h)
    return (axis[0]*s, axis[1]*s, axis[2]*s, math.cos(h))

def norm(q):
    n = math.sqrt(sum(c*c for c in q)); return tuple(c/n for c in q)

def rotv(q, v):
    x, y, z, w = q
    p = (v[0], v[1], v[2], 0.0)
    r = qmul(qmul(q, p), (-x, -y, -z, w))
    return r[:3]

def add(a, b): return (a[0]+b[0], a[1]+b[1], a[2]+b[2])
def dist(a, b): return math.sqrt(sum((a[i]-b[i])**2 for i in range(3)))
UP, RIGHT, FWD = (0,1,0), (1,0,0), (0,0,1)

class TB:
    def __init__(s):
        s.pos = (0.0, 0.0, 0.0); s.rot = (0.0, 0.0, 0.0, 1.0)
        s.samples = []; s.sd = []; s.path = 0.0; s.cur = False; s.stack = []
        s.events = []  # (kind, pathLen, pos)
    def ensure(s):
        if s.cur: return
        s.cur = True; s.samples.append(s.pos); s.sd.append(s.path)
    def Move(s, ln, yaw=0, pitch=0, roll=0, rise=0, side=0):
        s.ensure()
        mx = max(abs(yaw), abs(pitch), abs(roll))
        n = max(1, math.ceil(max(ln/0.45, mx/5)))
        half = qmul(qmul(aa(yaw/n*0.5, UP), aa(-pitch/n*0.5, RIGHT)), aa(roll/n*0.5, FWD))
        ds = ln/n
        for _ in range(n):
            s.rot = qmul(s.rot, half)
            s.pos = add(s.pos, rotv(s.rot, (side/n, rise/n, ds)))
            s.rot = norm(qmul(s.rot, half))
            s.path += ds
            s.samples.append(s.pos); s.sd.append(s.path)
    def S(s, l): s.Move(l)
    def T(s, d, r): s.Move(r*abs(d)*math.pi/180, yaw=d)
    def Pt(s, d, r): s.Move(r*abs(d)*math.pi/180, pitch=d)
    def Tw(s, l, d): s.Move(l, roll=d)
    def Helix(s, d, r, rise): s.Move(r*abs(d)*math.pi/180, yaw=d, rise=rise)
    def Loop(s, r, side): s.Move(2*math.pi*r, pitch=360, side=side)
    def Gap(s, x, y, z):
        s.cur = False; s.pos = add(s.pos, rotv(s.rot, (x, y, z))); s.path += math.sqrt(x*x+y*y+z*z)
    def Rot(s, yaw, pitch=0, roll=0):
        s.cur = False; s.rot = qmul(qmul(qmul(s.rot, aa(yaw, UP)), aa(-pitch, RIGHT)), aa(roll, FWD))
    def Push(s): s.stack.append((s.pos, s.rot, s.path))
    def Pop(s): s.pos, s.rot, s.path = s.stack.pop(); s.cur = False
    def Pad(s, size):
        s.cur = False
        c = add(s.pos, rotv(s.rot, (0, 0, size*0.5)))
        s.samples.append(c); s.sd.append(s.path + size*0.5)
        s.pos = c; s.path += size*0.5
    def Exit(s, yaw, size):
        s.cur = False; s.rot = qmul(s.rot, aa(yaw, UP))
        s.pos = add(s.pos, rotv(s.rot, (0, 0, size*0.5))); s.path += size*0.5
    def P(s, *a): s.cur = False
    def Checkpoint(s, along=0.3): s.events.append(("CP", s.path + along))
    def Goal(s, *a): s.events.append(("Goal", s.path))
    def __getattr__(s, name):  # Start, Stopper, Spikes, Sweeper ... は形状に影響しない
        return lambda *a: None

def parse_args(t):
    out = []
    for a in [x.strip() for x in t.split(",") if x.strip()]:
        if a in ("true", "false"): out.append(a == "true")
        elif re.fullmatch(r"-?[\d.]+f?", a): out.append(float(a.rstrip("f")))
        else: out.append(a)
    return out

def levels(src):
    src = re.sub(r"//[^\n]*", "", src)
    for m in re.finditer(r'name\s*=\s*"([^"]+)".*?build\s*=\s*b\s*=>\s*b(.*?)\}', src, re.S):
        calls = re.findall(r"\.(\w+)\(([^()]*)\)", m.group(2))
        yield m.group(1), calls

def run(path):
    src = open(path, encoding="utf-8").read()
    total = 0
    for i, (name, calls) in enumerate(levels(src)):
        tb = TB()
        for fn, args in calls:
            getattr(tb, fn)(*parse_args(args))
        bad = []
        for a in range(len(tb.samples)):
            for b in range(a+1, len(tb.samples)):
                if tb.sd[b] - tb.sd[a] < 4: continue
                d = dist(tb.samples[a], tb.samples[b])
                if d < 1.7: bad.append((d, tb.sd[a], tb.sd[b]))
        pts = tb.samples
        c = tuple((max(p[k] for p in pts)+min(p[k] for p in pts))/2 for k in range(3))
        r = max(dist(p, c) for p in pts)
        cps = sum(1 for e in tb.events if e[0] == "CP")
        print(f"STAGE {i+1} {name}: path {tb.path:.1f}  shellR {r+1.8:.1f}  CP {cps}  close {len(bad)}")
        for d, pa, pb in bad[:6]:
            print(f"    close {d:.2f} at path {pa:.1f} vs {pb:.1f}")
        total += len(bad)
    print("TOTAL close:", total)

run(sys.argv[1])
