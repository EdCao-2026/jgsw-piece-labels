# `.puzz` 存档格式（实测）

Jgsw 的存档就是 `NetworkedObject.ToByteArray()` 的输出（见 `SaveSlot.SaveScene`），
用 LiteNetLib 的 `NetDataWriter` 写的，小端。

```
int32  对象数
每个对象：
    int32   id
    int16   prefab 索引
    uint32  owner
    4 个组件，每个 = int32 长度 + 内容
```

组件按长度可以认出来（同一个 prefab 上组件顺序固定）：

| 长度 | 类型 | 载荷 |
|---|---|---|
| 1 | 空负载组件 ×2 | `bool dirty = false` |
| 53 | `NetworkedRigidbody` | `dirty(1) hasBody(1) sleep(1) kinematic(1) detect(1) pos(3f) euler(3f) vel(3f) angular(3f)` |
| 108± | `Piece` | 见下 |

## Piece 组件

```
bool    dirty（=1）
int32   字符串字节数
utf8    原图路径（本地相对路径或 https 链接）
int32 x, int32 y         Vector2Int position —— 这块在原图里的正确格坐标
float*4                  Vector4 offsets    —— 四条边的凹凸种子
int32 w, int32 h         Vector2Int size    —— 整张图 (列数, 行数)
int32 ox, oy, oz         Vector3Int positionOffset —— 吸附后相对根块的偏移
int32   attachedId       —— 吸附到哪个对象的 id，0 = 独立
```

## 关键结论

- `Piece.position` **就是这块该去的位置**，不需要图像识别、不需要凸凹配对
- 完成度公式来自 `AchievementManager.LateUpdate`：
  `progress = 1 - (根块数 - 1) / (总块数 - 1)`
  根块数 = 没有父块（`attached == null`）的块数
- 把所有块的 `attachedId` 指向同一块、`positionOffset` 设成相对偏移，就等于“全部拼好”
- 加载时走 `Attach(forceMove: true)`，**不会**触发 `PieceSnapped`，
  所以静态改存档无法增加 `totalconnections`（Champion Connector 成就）

## 校验方法

`tools/puzz.py` 读入再写出，四个存档（600 / 1125 / 2352 / 2400 片）**逐字节一致**。
