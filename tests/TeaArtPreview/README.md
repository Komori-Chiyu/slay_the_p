# 小菜茶会纹章自检

从仓库根目录运行，需 .NET 9 SDK。工具直接编译 `src/TeaArt.cs` 的 SVG 生成部分，用 `data` 中的颜色和标签选图，无需安装游戏或 Godot。

```sh
dotnet run --project tests/TeaArtPreview
dotnet run --project tests/TeaArtPreview -- Komori T01
dotnet run --project tests/TeaArtPreview -- 鈴宮鈴 badge --out ./output/art
```

每次执行都会解析全套 SVG 并检查画布尺寸。第一条命令输出七个徽记和每人三条路线的代表牌。后两条分别导出肉肉进攻和鈴的徽记。角色可用中文名或 Nano、Komori、Rin、Aine、Oto、Uru、Shiori。

默认输出在 `tests/TeaArtPreview/bin/preview`。打开终端给出的 HTML 路径即可离线查看，点击图案可保存单张 SVG。XML 和尺寸检查无法验证游戏内的字体、裁切和纹理加载效果。
