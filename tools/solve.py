# -*- coding: utf-8 -*-
"""把 .puzz 解成"已完成"状态：所有块吸附到一块根块上，进度 100%。

用法：
  python solve.py <输入.puzz> <输出.puzz> [--root nx ny]
原理：
  - 每块的 Piece.pos 就是它在原图里的正确格坐标（实测 slot1 完成档 pos 连续 0..W-1）
  - 把所有块的 attachedId 指向同一块（根），offset = (x-rootX, 0, y-rootY)
  - 根块保留 Rigidbody，位置放到原点上方一点点
"""
import sys, shutil
import puzz


def solve(inp, outp, root_pos=None):
    objs = puzz.load(inp)
    pieces = [o for o in objs if o.piece]
    if not pieces:
        raise SystemExit('没有 Piece')
    size = pieces[0].piece.size
    W, H = size

    if root_pos is None:
        root = next((o for o in pieces if o.piece.pos == (0, 0)), pieces[0])
    else:
        root = next(o for o in pieces if o.piece.pos == tuple(root_pos))
    rx, ry = root.piece.pos

    for ob in pieces:
        p = ob.piece
        if ob is root:
            p.attached = 0
            p.offset = (0, 0, 0)
            if ob.body:
                ob.body.update(pos=(0.0, 0.1, 0.0), euler=(0.0, 0.0, 0.0),
                               vel=(0.0, 0.0, 0.0), ang=(0.0, 0.0, 0.0), sleep=1)
        else:
            p.attached = root.id
            p.offset = (p.pos[0] - rx, 0, p.pos[1] - ry)

    # 重新拼组件 blob（Piece 一定在，按原顺序替换）
    for ob in objs:
        if not ob.piece:
            continue
        new_piece = puzz.rebuild_piece_blob(ob.piece)
        new_body = puzz.rebuild_body_blob(ob.body) if ob.body else None
        comps = []
        replaced_p = replaced_b = False
        for blob in ob.comps:
            if not replaced_p and len(blob) > 53:
                comps.append(new_piece); replaced_p = True
            elif not replaced_b and len(blob) == 53:
                comps.append(new_body if new_body else blob); replaced_b = True
            else:
                comps.append(blob)
        ob.comps = comps

    n = puzz.dump(objs, outp)
    roots = sum(1 for o in objs if o.piece and o.piece.attached == 0)
    progress = 1.0 if roots == 1 else (1 - (roots - 1) / max(len(objs) - 1, 1))
    print(f'{outp}: {len(objs)} 块 {W}x{H}, 根块 {roots}, 预计进度 {progress*100:.0f}%, {n} 字节')
    return dict(count=len(objs), roots=roots, progress=progress, size=(W, H))


if __name__ == '__main__':
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    inp, outp = args[0], args[1]
    root = None
    for a in sys.argv[1:]:
        if a.startswith('--root'):
            root = tuple(int(v) for v in a.split('=')[1].split(','))
    solve(inp, outp, root)
