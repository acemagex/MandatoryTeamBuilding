# Drafts for the netcode steps N5 and N6

**A step's drafts leave this folder when it is built:** N2's, N3's and N4's are in `src\` and `test\` since 2026-12-25. What the rest is for is in [the pages](../../docs/design/netcode-design.md#part-4-build-order), one for each step. Written on 2026-12-23 against commit `cbe5249` of the refactor branch. On 2026-12-24 they compiled, also with the parts that need the game, and all 101 offline tests passed. Nothing has run in the game.

| Folder | What | Needs the game |
|---|---|---|
| `Core` | Packing, limp bodies. Goes to `src\Core` | no |
| `App` | `HomeStream.cs`: UDP on a home network. The other two are pieces for the writer, the reader and the order in a frame | no |
| `Ship`, `Players` | What touches the game's parts and bodies | yes |
| `test` | The offline tests, for `test\` | no |

A file that says **"pieces, not a file"** at the top shows what changes in a file that another step or the refactor makes. The compiler can't take it.

`Core`, `App` and `test` are as they are after the last step. So N5's `Speaker` and `Tags` take the place of N2's `src\Core\Travel.cs`.

**Compiling:** each step's files are compiled in `src\` and `test\` when it is built. A script did it for all of them together before that, on a copy of the old code: `try.ps1`, in git until `1cd5e92`.
