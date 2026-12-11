# -*- coding: utf-8 -*-
"""把解好的 .puzz 装进指定存档槽（自动备份、可还原）。

用法：
  python install.py <解好的.puzz> <槽号 1-4>      # 安装（先备份该槽原文件）
  python install.py --list                        # 看当前各槽状态
  python install.py --restore <槽号>              # 用最近一次备份还原该槽
"""
import os, shutil, sys, time

SAVE = r'C:\Program Files (x86)\Steam\steamapps\common\Jgsw\Jgsw\Save'
BK = r'C:\Users\admin\Desktop\Qbot\jgsw\backup-20261211\installed'


def slot_files(n):
    return [os.path.join(SAVE, f'slot{n}.puzz'), os.path.join(SAVE, f'slot{n}.txt'), os.path.join(SAVE, f'slot{n}.png')]


def list_slots():
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import puzz
    for n in range(1, 5):
        p = os.path.join(SAVE, f'slot{n}.puzz')
        if not os.path.exists(p):
            print(f'slot{n}: 空')
            continue
        meta = ''
        t = os.path.join(SAVE, f'slot{n}.txt')
        if os.path.exists(t):
            meta = open(t, encoding='utf-8').read().strip().replace('\n', ' | ')
        try:
            objs = puzz.load(p)
            roots = sum(1 for o in objs if o.piece and o.piece.attached == 0)
            prog = 1 - (roots - 1) / max(len(objs) - 1, 1)
            print(f'slot{n}: {len(objs)} 块, 进度 {prog*100:.0f}%, {os.path.getsize(p)} 字节 | {meta}')
        except Exception as e:
            print(f'slot{n}: 解析失败 {e} | {meta}')


def install(src, n):
    os.makedirs(BK, exist_ok=True)
    stamp = time.strftime('%Y%m%d-%H%M%S')
    for f in slot_files(n):
        if os.path.exists(f):
            shutil.copy2(f, os.path.join(BK, f'{os.path.basename(f)}.{stamp}'))
    shutil.copy2(src, os.path.join(SAVE, f'slot{n}.puzz'))
    print(f'已把 {os.path.basename(src)} 装入 slot{n}；原文件备份在 {BK}')


def restore(n):
    picks = sorted([f for f in os.listdir(BK) if f.startswith(f'slot{n}.')], reverse=True) if os.path.isdir(BK) else []
    if not picks:
        print('没有备份')
        return
    done = set()
    for name in picks:
        orig = name.split('.puzz.')[0].split('.txt.')[0].split('.png.')[0]
        key = name.rsplit('.', 1)[0]
        if key in done:
            continue
        shutil.copy2(os.path.join(BK, name), os.path.join(SAVE, key))
        done.add(key)
        print('还原', key)


if __name__ == '__main__':
    if len(sys.argv) < 2 or sys.argv[1] == '--list':
        list_slots()
    elif sys.argv[1] == '--restore':
        restore(int(sys.argv[2]))
    else:
        install(sys.argv[1], int(sys.argv[2]))
