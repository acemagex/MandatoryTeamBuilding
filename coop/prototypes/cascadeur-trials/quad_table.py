# The answer of quad.py's compare as a table: python quad_table.py <c.out>
import ast, json, sys
t = open(sys.argv[1], encoding='utf-8').read(); v = ast.literal_eval(json.JSONDecoder().raw_decode(t[t.index('{'):])[0]['value'])['cm and degrees off']; ks = list(v)
print('%-13s' % 'cm/deg off', *['%8s' % k for k in ks])
for s in v[ks[0]]: print('%-13s' % s, *['%4.0f/%-3.0f' % tuple(v[k][s]) for k in ks])
x = sorted(v[k][s][0] for k in ks for s in v[k]); print('middle %.0f cm, 9 of 10 under %.0f cm, most %.0f cm' % (x[len(x)//2], x[len(x)*9//10], x[-1]))
