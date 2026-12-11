# -*- coding: utf-8 -*-
"""Jgsw .puzz 读写库（纯静态，不碰游戏进程）。

格式（实测定标）：
  int count
  每个对象:
    int   id
    short prefab
    uint  owner
    4 个组件，每个是  int len + len 字节
      len==53  -> NetworkedRigidbody
      len==108 -> Piece（长度随 texturePath 变）
      len==1   -> 空负载组件
Rigidbody 载荷: bool has + bool sleep + bool kinematic + bool detect + Vector3 pos + Vector3 euler + Vector3 vel + Vector3 ang
Piece 载荷:     bool + int strlen + utf8 + Vector2Int pos + Vector4 offsets + Vector2Int size + Vector3Int offset + int attachedId
"""
import struct

I32 = struct.Struct('<i')
I16 = struct.Struct('<h')
U32 = struct.Struct('<I')
F32 = struct.Struct('<f')


class Piece:
    __slots__ = ('pos', 'offsets', 'size', 'offset', 'attached', 'path')

    def __init__(self, pos, offsets, size, offset, attached, path):
        self.pos = pos            # 正确的网格坐标 (x, y)
        self.offsets = offsets    # 边的凸凹种子
        self.size = size          # 拼图整体 (宽, 高)
        self.offset = offset      # 相对根块的偏移（吸附后用）
        self.attached = attached  # 吸附到的对象 id，0=独立
        self.path = path


class Obj:
    __slots__ = ('id', 'prefab', 'owner', 'comps', 'piece', 'body')

    def __init__(self, oid, prefab, owner, comps):
        self.id = oid
        self.prefab = prefab
        self.owner = owner
        self.comps = comps
        self.piece = None
        self.body = None


def _read_str(b, o):
    n = I32.unpack_from(b, o)[0]
    o += 4
    s = b[o:o + n].decode('utf-8')
    return s, o + n


def _parse_piece(blob):
    o = 0
    dirty = blob[o]; o += 1
    if not dirty:
        return None
    path, o = _read_str(blob, o)
    px, py = struct.unpack_from('<ii', blob, o); o += 8
    ox, oy, oz, ow = struct.unpack_from('<ffff', blob, o); o += 16
    sx, sy = struct.unpack_from('<ii', blob, o); o += 8
    vx, vy, vz = struct.unpack_from('<iii', blob, o); o += 12
    att = I32.unpack_from(blob, o)[0]; o += 4
    if o != len(blob):
        raise ValueError(f'piece 载荷长度不符 {o} != {len(blob)}')
    return Piece((px, py), (ox, oy, oz, ow), (sx, sy), (vx, vy, vz), att, path)


def _parse_body(blob):
    o = 0
    dirty = blob[o]; o += 1
    if not dirty:
        return None
    has = blob[o]; o += 1
    if not has:
        return None
    sleep, kin, detect = struct.unpack_from('<BBB', blob, o); o += 3
    pos = struct.unpack_from('<fff', blob, o); o += 12
    eul = struct.unpack_from('<fff', blob, o); o += 12
    vel = struct.unpack_from('<fff', blob, o); o += 12
    ang = struct.unpack_from('<fff', blob, o); o += 12
    if o != len(blob):
        raise ValueError(f'body 载荷长度不符 {o} != {len(blob)}')
    return dict(sleep=sleep, kinematic=kin, detect=detect, pos=pos, euler=eul, vel=vel, ang=ang)


def load(path):
    data = open(path, 'rb').read()
    n = I32.unpack_from(data, 0)[0]
    o = 4
    objs = []
    for _ in range(n):
        oid = I32.unpack_from(data, o)[0]
        prefab = I16.unpack_from(data, o + 4)[0]
        owner = U32.unpack_from(data, o + 6)[0]
        o += 10
        comps = []
        for _c in range(4):
            ln = I32.unpack_from(data, o)[0]; o += 4
            comps.append(data[o:o + ln]); o += ln
        ob = Obj(oid, prefab, owner, comps)
        for blob in comps:
            if len(blob) == 53:
                ob.body = _parse_body(blob)
            elif len(blob) > 53:
                try:
                    ob.piece = _parse_piece(blob)
                except Exception:
                    pass
        objs.append(ob)
    if o != len(data):
        raise ValueError(f'解析结束于 {o}，文件 {len(data)}')
    return objs


def _pack_str(s):
    b = s.encode('utf-8')
    return I32.pack(len(b)) + b


def dump(objs, path):
    out = bytearray(I32.pack(len(objs)))
    for ob in objs:
        out += I32.pack(ob.id) + I16.pack(ob.prefab) + U32.pack(ob.owner)
        for blob in ob.comps:
            out += I32.pack(len(blob)) + blob
    open(path, 'wb').write(bytes(out))
    return len(out)


def rebuild_piece_blob(pc):
    b = bytearray()
    b += b'\x01'
    b += _pack_str(pc.path)
    b += struct.pack('<ii', *pc.pos)
    b += struct.pack('<ffff', *pc.offsets)
    b += struct.pack('<ii', *pc.size)
    b += struct.pack('<iii', *pc.offset)
    b += I32.pack(pc.attached)
    return bytes(b)


def rebuild_body_blob(bd):
    b = bytearray()
    b += b'\x01'                      # dirty
    b += bytes([1, bd['sleep'], bd['kinematic'], bd['detect']])
    b += struct.pack('<fff', *bd['pos'])
    b += struct.pack('<fff', *bd['euler'])
    b += struct.pack('<fff', *bd['vel'])
    b += struct.pack('<fff', *bd['ang'])
    return bytes(b)


def describe(objs):
    pieces = [o for o in objs if o.piece]
    bodies = [o for o in objs if o.body]
    sizes = {o.piece.size for o in pieces}
    roots = sum(1 for o in pieces if o.piece.attached == 0)
    print(f'对象 {len(objs)} | 有 Piece {len(pieces)} | 有 Rigidbody {len(bodies)} | size {sizes} | 独立根 {roots}')
    xs = [o.piece.pos[0] for o in pieces]
    ys = [o.piece.pos[1] for o in pieces]
    print(f'pos 范围 x {min(xs)}..{max(xs)}  y {min(ys)}..{max(ys)}')
    paths = {o.piece.path for o in pieces}
    print(f'原图地址 {len(paths)} 种: {list(paths)[:2]}')
    if bodies:
        b = bodies[0].body
        print('示例 Rigidbody:', {k: (round(v, 3) if isinstance(v, float) else v) for k, v in b.items()})
    if pieces:
        p = pieces[0].piece
        print('示例 Piece: pos', p.pos, 'size', p.size, 'offset', p.offset, 'attached', p.attached, 'offsets', p.offsets)


if __name__ == '__main__':
    import sys
    path = sys.argv[1] if len(sys.argv) > 1 else r'C:\Program Files (x86)\Steam\steamapps\common\Jgsw\Jgsw\Save\slot3.puzz'
    objs = load(path)
    describe(objs)

