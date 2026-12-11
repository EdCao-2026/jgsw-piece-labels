# -*- coding: utf-8 -*-
"""生成"只差一块"的存档：全部归位，只留 1 块在拼板外。

根块数 = 2 → progress = 1 - 1/(N-1)，N=2400 时 99.958%。
用户把那一块拖上去后 progress 跳到 1，触发 AchievementManager 的
num2<1 且 progress>=1 分支 → 写 bestcompletion。

用法：python solve_almost.py <输入.puzz> <输出.puzz> [--loose x,y]
"""
import sys
import puzz


def solve_almost(inp, outp, loose_pos=(0, 0)):
    objs = puzz.load(inp)
    pieces = [o for o in objs if o.piece]
    W, H = pieces[0].piece.size

    loose = next(o for o in pieces if o.piece.pos == tuple(loose_pos))
    root = next(o for o in pieces if o is not loose)
    rx, ry = root.piece.pos

    for ob in pieces:
        p = ob.piece
        if ob is root:
            p.attached = 0
            p.offset = (0, 0, 0)
            if ob.body:
                ob.body.update(pos=(0.0, 0.1, 0.0), euler=(0.0, 0.0, 0.0),
                               vel=(0.0, 0.0, 0.0), ang=(0.0, 0.0, 0.0), sleep=1)
        elif ob is loose:
            p.attached = 0
            p.offset = (0, 0, 0)
            if ob.body:
                # 拼板右侧外、零件区里：拼板 x 范围 [-W/2, W/2]
                ob.body.update(pos=(W / 2.0 + 3.0, 0.1, 0.0), euler=(0.0, 0.0, 0.0),
                               vel=(0.0, 0.0, 0.0), ang=(0.0, 0.0, 0.0), sleep=1)
        else:
            p.attached = root.id
            p.offset = (p.pos[0] - rx, 0, p.pos[1] - ry)

    for ob in objs:
        if not ob.piece:
            continue
        new_piece = puzz.rebuild_piece_blob(ob.piece)
        # 根块和留出的块必须有刚体数据；原档里吸附过的块只有 2 字节空刚体
        if (ob is root or ob is loose) and not ob.body:
            ob.body = dict(sleep=1, kinematic=0, detect=1,
                           pos=(0.0, 0.1, 0.0), euler=(0.0, 0.0, 0.0),
                           vel=(0.0, 0.0, 0.0), ang=(0.0, 0.0, 0.0))
        new_body = puzz.rebuild_body_blob(ob.body) if ob.body else None
        comps, rp, rb = [], False, False
        for blob in ob.comps:
            if not rp and len(blob) > 53:
                comps.append(new_piece); rp = True
            elif not rb and len(blob) <= 53 and len(blob) != 1:
                comps.append(new_body if new_body else blob); rb = True
            else:
                comps.append(blob)
        ob.comps = comps

    n = puzz.dump(objs, outp)
    roots = sum(1 for o in objs if o.piece and o.piece.attached == 0)
    progress = 1 - (roots - 1) / max(len(objs) - 1, 1)
    print(f'{outp}: {len(objs)} 块 {W}x{H}, 根块 {roots}, 进度 {progress*100:.3f}%, {n} 字节')
    print(f'  留出的那块: pos={loose.piece.pos}, 世界坐标 {tuple(round(v,2) for v in loose.body["pos"])}')
    return dict(roots=roots, progress=progress)


if __name__ == '__main__':
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    loose = (0, 0)
    for a in sys.argv[1:]:
        if a.startswith('--loose'):
            loose = tuple(int(v) for v in a.split('=')[1].split(','))
    solve_almost(args[0], args[1], loose)
