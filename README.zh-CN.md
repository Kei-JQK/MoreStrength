# More Strength — 《The Long Drive》力量模组（RevaMP / BepInEx）

版本 **0.2.0** ｜ 目标：The Long Drive **beta 分支 2024.11.26b** ＋ TLD RevaMP 0.69.x
插件 GUID：`keijqk.morestrength` ｜ 许可证：GPL-3.0

搬得动更重的东西，推得动更重的车，长按 F 能把东西扔得更远。只改游戏本来就有的 6 个 public 字段，没有
Harmony 补丁、不改游戏文件、不碰存档。

> **由 AI 协助**：代码与文档有 AI 助手参与，设计取舍和在游戏里的逐项验证由作者完成。源码约 240 行，装之前建议通读。
> 仓库：<https://github.com/Kei-JQK/MoreStrength>

---

## 0. 关于版本号

- **0.1.0**：首个公开版（搬运、推车）。
- **0.2.0**：新增 `ThrowMultiplier`，长按 F 蓄力投掷的距离可调；轻放（点一下 F 就松）不受影响。
- 之后：修 bug 加 `0.1.1` 这一位，加功能加 `0.2.0` 这一位；等字段用法和联机表现都稳定了再上 `1.0.0`。

游戏本体还在 beta 分支（2024.11.26b），一旦游戏更新改了这几个字段名，mod 必须跟着重编译 —— 这也是先留在 0.x 的理由。

## 1. 它做了什么

6 个独立旋钮，全在 `BepInEx\config\keijqk.morestrength.cfg`，**游戏运行中改也即时生效**；设置卡里是输入框，
键入数字回车即可：

| 配置项 | 作用 | 原版 | 默认 |
| --- | --- | --- | --- |
| `CarryMaxKg` | 能搬动的最大质量（kg）。**“搬不动 60L 桶”的总开关** | 85 | 500 |
| `HoldSpeed` | 手里物体的速度上限（m/s） | 6 | 12 |
| `DropDistance` | 物体落后手部多少米才脱手 | 1.25 | 4 |
| `PushMultiplier` | 按推车键推车时的推力倍率 | 1 | 3 |
| `PushGripMultiplier` | “抓住车拖行”的推握力倍率 | 1 | 3 |
| `ThrowMultiplier` | **长按 F 蓄力投掷**的速度倍率（轻放不变） | 1 | 2 |

写入的字段：

```
fpscontroller.maxWeight        搬运质量上限
fpscontroller.maxPickupForce   手持速度上限
fpscontroller.dropDist         脱手距离
mainscript.pushForce           推车力（pushablescript.Push 里读的就是它）
fpscontroller.pushgripForce    推握力（fpscontroller.Move 里用）
fpscontroller.throwForceM      长按 F 蓄力投掷的速度倍率（fpscontroller.Drop 里用）
```

### 投掷（长按 F）怎么算的

`fpscontroller.Drop` 分两条路：

```
throwForce > minThrowForce   ->  pickupable.Drop(Th.forward * throwForce * throwForceM)   // 蓄力投掷
否则                          ->  pickupable.Drop()                                       // 轻放，原版距离
```

`throwForce` 在按住 F 时从 0.2 蓄到 1，松手归零；蓄满时投掷速度 = `throwForce * throwForceM`。
`ThrowMultiplier` 只缩放 `throwForceM`，所以**轻放（F 一碰就松）走的是第二条路，距离和原版一模一样**。

`pickupable.Drop(Vector3)` 是速度增量：`RB.velocity = v1 + throwForce * Time.fixedDeltaTime / RB.mass`。
所以同样的倍率，轻的东西飞得远；45 kg 的油桶还是得靠更大的倍率才扔得动 —— 想扔重物就把
`ThrowMultiplier` 调到 10 以上。

## 2. 为什么原版连 60L 的桶都搬不动

`fpscontroller.PickedUpForceAdd`：

```
weightM = InverseLerp(maxWeight, minWeight, 物品质量)
手持速度 = ClampMagnitude(..., maxPickupForce * weightM)
行走速度 = FdefMaxSpeed * weightM        // fpscontroller.Move
```

物品质量 **≥ maxWeight 时 `weightM = 0`**：手持速度被夹到 0，行走速度也变成 0，桶就“钉”在地上；
再拖超过 `dropDist` 自动脱手。原版 `maxWeight = 85`，装满的 60 L 桶加上容器重量正好越线。

抬到 500 后，60–300 kg 的桶、发动机、轮胎都正常搬，且**仍按重量自然变慢**（300 kg 时约 40% 移速），
重量感还在。

## 3. 实现上的两个要点

**设置页是可直接输入的数字框。** RevaMP 的设置卡只对**带范围**的数字画 `− 值 +` 步进器，对**不带范围**的
数字画输入框（`ModsScreen.Settings.cs` 的 `Control()`，Trailer Hitches 那种）。所以这些项都去掉了
`AcceptableValueRange`，改在代码里做上下限钳制 —— 既拿到输入框，也不会因为手滑输入 999999 把车弹到天上。

**切换场景后不会失效。** 这个游戏在进主菜单/进世界时会销毁 BepInEx 的 manager 对象，**连普通的
`DontDestroyOnLoad` 对象一起清掉**（RevaMP 自己也为此加了 `hideFlags = HideAndDontSave`）。所以运行对象用
`HideFlags.HideAndDontSave`，再挂一个**静态**的 `SceneManager.sceneLoaded` 回调，每次场景加载后检查它是否
还活着、没了就重建 —— 读档、重进世界、重开一局都能自愈。

## 4. 安装

已安装到：

```
F:\app\steam\steamapps\common\The Long Drive\BepInEx\plugins\MoreStrength\MoreStrength.dll
```

手动安装：解压 `MoreStrength-0.2.0.zip` 到游戏根目录（zip 内是 `BepInEx/plugins/MoreStrength/MoreStrength.dll`），
或把 DLL 放进 `BepInEx\plugins\` 下任意**一个**子文件夹。

> 不要同时放两份。BepInEx 遇到同 GUID 同版本会打印 `Skipping [More Strength ...] because a newer version exists`
> 并只加载其中一份，出问题时很难判断跑的是哪份。

## 5. 怎么确认它在工作

进世界后看 `BepInEx\LogOutput.log`：

```
[Info   :More Strength] More Strength 0.2.0 loaded: carry 500 kg, push x3
[Info   :More Strength] applied to player: maxWeight 85 -> 500, hold 6 -> 12, dropDist 1.25 -> 4,
                        pushForce 500 -> 1500, pushgrip 300 -> 900, throwForceM 1000 -> 2000
```

只有 `loaded:` 而没有 `applied to player:` → 还在主菜单，正常。改了数值但 `->` 后面没变 → 检查改的是不是这份 cfg。

## 6. 调参建议

| 想要的效果 | CarryMaxKg | HoldSpeed | DropDistance | PushMultiplier | PushGripMultiplier |
| --- | --- | --- | --- | --- | --- |
| 只解决 60L 桶（最接近原版） | 200 | 8 | 2 | 1 | 1 |
| 默认（推荐先试这个） | 500 | 12 | 4 | 3 | 3 |
| 大力士 | 1500 | 20 | 6 | 5 | 5 |
| 徒手挪车 | 2500+ | 30 | 8 | 10 | 10 |

`ThrowMultiplier` 单独调：`2` 是默认（轻物大约扔一倍远），想扔重物就 `5`–`10`；上限 100。

> 车整备质量约 1.2 t：`CarryMaxKg` 低于 1200 时车拎不起来（`weightM` 仍为 0），只会更好推。

## 7. 联机（RevaMP 多人）

- **搬运 / 投掷**：每个玩家只改自己 `fpscontroller` 的字段，属于本地玩家物理，联机照常生效。
- **推车**：RevaMP 会把你的推力转发给“这辆车的拥有者”结算（`Net/Entities/Push.cs`，用的是**物主机器**上的
  `mainscript.pushForce`）。推别人的车以对方机器的设置为准；建议双方装同一份、同一套数值。
- 本模组**没有**注册 RevaMP 的多人 API，不会被“必需模组”检查拦住，也不强制队友安装。

## 8. 和 Workshop 那个“更多力气”mod 的关系

`Rodney_Dawn_Carryweight2.dll`（作者 Rodney Dawn，TLDLoader 模组）每帧只写两个字段：

```
mainscript.M.player.maxWeight = 350;
mainscript.M.player.maxPickupForce = 350;
```

1. 它现在没被加载：RevaMP 的 TLDLoader 兼容层只从 `BepInEx\TLDLoaderMods` 读 Loader 模组，而它在
   `Documents\TheLongDrive\Mods`。
2. 它写的两个字段在 beta 里仍存在，挪到 `BepInEx\TLDLoaderMods` 大概率能用；但没有推车、没有投掷、没有防脱手，
   `350/350` 是死值，且会与本模组每帧互相覆盖。**二选一**。

## 9. 重新编译

```
powershell -ExecutionPolicy Bypass -File build.ps1 -Deploy
```

- Windows 自带 `csc.exe`（.NET Framework 4.8，C# 5），不需要装 .NET SDK；
- 自动从 Steam 注册表/库列表找游戏目录，也可 `-GameDir "路径"`；
- 引用 `Managed\` 的 `mscorlib.dll`、`netstandard.dll`、`UnityEngine*.dll`、`Assembly-CSharp.dll` 和 BepInEx；
- 源码：`Plugin.cs`；诊断插件源码在 `probe\Probe.cs`（自动读档、读运行值、打印后退出，不分发）。

## 10. 卸载

删掉 `BepInEx\plugins\MoreStrength` 文件夹；配置在 `BepInEx\config\keijqk.morestrength.cfg`。

## 11. 发布到 RevaMP 模组列表

RevaMP 没有“上传 mod”的表单或仓库目录。进游戏里的 Mods 列表靠的是 `TLD-RevaMP/TLD-RevaMP` 仓库
`packaging/mods.json`（format 1）里的一条记录：

1. 把 zip 作为 **GitHub Release** 的 asset 发出来（URL 必须是 HTTPS 的 GitHub release asset）；
2. 向 `TLD-RevaMP/TLD-RevaMP` 的 **`dev`** 分支提 PR，在 `packaging/mods.json` 的 `mods` 数组里加一条
   （`id` 用插件 GUID，`sha256` 是 **DLL** 的哈希而不是 zip 的，`size` 是 zip 的下载大小，`file` 是 zip 内 DLL 路径）；
3. 先发 Discord 找作者聊（没有专门的提交入口）。

## 12. AI 参与说明

- **怎么做的**：设计取舍、参数取什么值、在游戏里怎么验证，都是作者定的；代码与文档由 AI 助手参与完成，
  参考的是反编译出来的游戏自身方法（`fpscontroller.PickedUpForceAdd`、`fpscontroller.Move`、
  `pushablescript.Push`、`fpscontroller.Drop`）。
- **怎么验证的**：写了一个诊断插件，进游戏自动读档、读回运行时的真实字段值，改前改后对比；上面那些
  `weightM`、`rbVel` 数字和日志都是它读出来的，不是推测。
- **给评审的提醒**：AI 写的代码该按“未审核代码”对待，仓库里只有 240 行左右，重点看它只写 6 个 public 字段、
  没有 Harmony、没有碰存档即可。

### 已知限制

- 只影响**本地玩家**（自己搬、自己推、自己扔），不改变 NPC/队友的力量。
- 游戏更新到新 beta 构建并重命名字段后，需要按新的 `Assembly-CSharp.dll` 重新编译。
