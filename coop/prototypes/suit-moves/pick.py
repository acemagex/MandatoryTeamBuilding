# pick.py <file> <key>: finds a key in an answer of the bridge, however deep and in whatever text it is wrapped, and prints it as JSON. Exit 1 when it isn't there.
import ast, json, sys
def read(t):
    for a, b in ('{}', '[]'):
        i, j = t.find(a), t.rfind(b)
        if 0 <= i < j:
            for how in (json.loads, ast.literal_eval):
                try: return how(t[i:j+1])
                except (ValueError, SyntaxError): pass
def find(v, key):
    if isinstance(v, str): v = read(v)
    if isinstance(v, dict) and key in v: return [v[key]]
    for x in v.values() if isinstance(v, dict) else v if isinstance(v, (list, tuple)) else ():
        r = find(x, key) if isinstance(x, (dict, list, tuple, str)) else None
        if r: return r
r = find(open(sys.argv[1], encoding='utf-8', errors='replace').read(), sys.argv[2])
if r is None: sys.exit(1)
print(json.dumps(r[0], separators=(',', ':')))
