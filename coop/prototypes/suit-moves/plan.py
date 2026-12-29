# What the shell scripts need to know of moves.py, so that it stands there only once. Needs numpy (Blender's Python).
# plan.py <suit.glb> clips <move>: a line for each clip: name, first and last frame, how to check it | repeat <move> | stamp <move>: changes when the poses do | show <move>: file, title, then what film.py is told | round <number>
import hashlib, os, sys
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, moves
from suitpose import Suit
def main(a):
    what, name = a[1], a[2]
    if what == 'round': return ' '.join(moves.ROUNDS[int(name)])
    m = moves.MOVES[name](Suit(a[0])); names = list(m['clips']); times = 3 if m.get('loop') else 1; kind = '--free' if m['free'] else '--upper' if m.get('upper') else ''
    if what == 'repeat': return str(times)
    if what == 'clips':      # a loop is laid out three times and the middle one is cut out
        shift = m['last'] if times > 1 else 0; return '\n'.join(' '.join([n, str(x + shift), str(y + shift), '--loop' if loop else '', kind]).strip() for n, (x, y, loop) in m['clips'].items())
    if what == 'stamp': return hashlib.sha1(repr([(f, [(n, np.round(v, 6).tolist()) for n, v in sorted(p.items())]) for f, p in sorted(m['keys'].items())] + [sorted(m['clips'].items()), m['last'], m['free']]).encode()).hexdigest()
    if what == 'show':
        s = moves.SHOW[name]; n = s[0].split('-')[0]; return '\n'.join([s[0], '%s  %s' % (n, s[1]), ','.join('@/%s.clip%s' % (c, '*2' if m['clips'][c][2] and name == 'thrust' else '') for c in names) if len(names) > 1 else '@/%s.clip' % names[0], s[2] if len(s) > 2 else '' if len(names) > 1 else '--times 2'])
if __name__ == '__main__': print(main(sys.argv[1:]))
