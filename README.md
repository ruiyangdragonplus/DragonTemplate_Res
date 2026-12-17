# Res：资源仓

美术、策划在这里工作。程序的主仓把这个仓库作为子模块引用，两边用的是同一份文件。

| 目录 | 放什么 | 谁改 |
|---|---|---|
| `ArtProject/` | 美术用的 Unity 工程，直接用 Unity Hub 打开 | 美术 |
| `ArtProject/Assets/Res/` | 全部游戏资源 | 美术 |
| `ArtProject/Assets/ThirdParty/` | 第三方插件，可以直接往里加 | 美术、程序 |
| `ArtProject/Assets/ArtTools/` | 美术工程自己的工具，含「更新代码」 | 程序 |
| `Configs/` | 配置表 | 策划 |

## 第一次打开美术工程

1. 克隆本仓库，电脑上要装有 git。
2. 用 Unity Hub 打开 `ArtProject/`。
3. 等进度条走完。工程会自动取一次代码，然后自己重开一次。期间不要动预制体。

## 平时

- 工具栏右侧的「更新代码」亮红点，说明程序更新了代码，点一下「立即更新」。
- 预制体上出现脚本丢失，先点「更新代码」。还不行找程序。
- 要加插件，放进 `Assets/ThirdParty/`，提交到本仓库即可，程序那边拉取后就能看到。
- 要加 Unity 包管理器里的包，找程序。

## 提交时注意

只提交 `Assets/Res`、`Assets/ThirdParty` 和 `Configs` 里的改动。`Assets` 下的其他目录和 `ProjectSettings` 是「更新代码」取来的，已经被忽略，不会出现在提交列表里。`Packages` 由程序维护，出现改动时不要提交，告诉程序。

## 这个工程里的代码是怎么来的

工程里的 `.cs` 文件是空的，只为了让预制体找得到脚本。真正的逻辑是程序那边流水线导出的 DLL，放在本仓库的 `dll` 分支，「更新代码」把它取到 `Library/RuntimeDll`。`dll` 分支由流水线维护，永远只有一个提交，不要手动改它。

程序侧说明见主仓 `docs/RES_DLL_SYNC_SPEC.md`。
