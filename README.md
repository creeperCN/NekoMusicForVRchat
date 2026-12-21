# 岁暮音乐 · NekoMusicForVRchat

Unity 2022.3.22f1 / VRChat Worlds SDK 3.10.7 / UdonSharp。首版面向 Windows，提供世界空间 KTV 点歌屏。

本程序接入 Neko歌姬计划 API，API 技术来源：Neko歌姬计划。

[完整独立源码](https://github.com/creeperCN/NekoMusicForVRchat) · [平台文档](https://github.com/FantasyNetworkCN/NekoMusicDocs) · [API 使用协议](https://github.com/FantasyNetworkCN/NekoMusicDocs/blob/main/LICENSE)

## 使用范围

- 在本期 18 首曲目中按歌名、歌手或编号搜索。每页 5 首，每个玩家单独浏览。世界运行时不支持在线搜索全库。
- 全房共享最多 16 首（含当前歌曲），同曲去重。点歌人来自请求发起者的 VRChat 昵称。队列所有者处理请求、切歌、暂停和时间同步。音量与重试只影响本机。
- 按本地播放时间显示歌词。支持 Neko 逐字或逐词时间戳、单时间标签 LRC、纯音乐提示。若缺少可靠的逐词宽度或时间数据则按行显示。五行滚动，显示封面与下一首。
- 构建时使用平台返回的同源 MP3 路径，播放时由用户直接访问 music.nekocore.cn。未设置 ESA、账号或常驻外部服务器。播放器依赖平台地址与曲目授权有效，失效时需刷新目录。公开实例上线前确认域名配置、音乐及歌词使用权。
- 验证范围为 Unity Windows 目标编译、预制件绑定、编辑器搜索和模拟歌词渲染。仍需在 VRChat 双客户端验证 AVPro MP3 音频、加入同步、移交所有权、切歌和域名权限。Unity 编辑器无法代替 AVPro 实机验证。

## 安装

1. 使用已有的 VRChat Worlds 工程，在 Unity 关闭时合并本仓库的 Assets 目录。保留所有 .meta 文件。工具脚本可以留在仓库中。
2. 本软件使用小米 MiSans 字体。先阅读[小米 MiSans 官方许可](https://hyperos.mi.com/font/zh/download/)。同意后，在 PowerShell 7 执行下列命令并将路径改成 Unity 工程根目录。脚本从小米官网下载并校验原版 Medium，安装到 Assets/Ktv/MiSans-Medium.ttf。开发者的缓存目录可用 -Cache 指定。仓库不提供字体副本。

   ~~~powershell
   ./tools/ktv/install-font.ps1 -AcceptMiSansLicense -Project 'D:\Worlds\MyWorld'
   ~~~

3. 打开 Unity，将 Assets/Ktv/Suimu.prefab 拖入有 VRC Scene Descriptor 的场景。屏幕宽约 2.04 米，朝向本地负 Z。也可执行 New Year Eve → KTV → Rebuild music screen 自动安装或重建。若场景含 KTV screen 锚点，将按原地图的墙面方向定位。保存场景。
4. 允许外部网址访问，按需在世界设置中添加 music.nekocore.cn。先在私有房间验证。编辑器测试入口为 KtvCheck.Preview，需已有预制件。KtvCheck.Run 与 KtvBuilder.Batch 专用于原地图的批量场景集成，会保存主场景。

## 更新曲目

在同意 Neko歌姬计划 API 协议并确认有权使用曲目的前提下，以 PowerShell 7 运行下列命令。独立仓库按仓库内 Assets 更新，地图仓库按 NewYearEve/Assets 更新。将更新后的 catalog.json 同步到 Unity 项目后执行重建菜单。脚本用匿名搜索及文件解析接口，筛选允许播放且平台返回标准同源 MP3 路径的结果，不保存音频或平台歌词。整表替换前请核对搜索结果，保留原版本以便回退。

~~~powershell
./tools/ktv/catalog.ps1 -Queries '新年','纯音乐' -PerQuery 3
~~~

## 许可和素材

- 本仓库自主编写的 KTV 源码采用 GNU AGPL-3.0-only，见公开仓库 LICENSE。采用独立实现，交互参考 [NekoMusicForPc](https://github.com/FantasyNetworkCN/NekoMusicForPc)。平台 API 另有强制开源、署名及非商业使用条件，商业接入需事先取得书面许可。
- [MiSans Medium](https://hyperos.mi.com/font/zh/download/) 来自小米，按原许可嵌入，未改编，不得单独再分发。tools/ktv/MiSans.import 仅含 Unity 导入参数和引用 GUID。圆角贴图由 KtvBuilder 生成，背景为自编 Shader。
- VRChat SDK 和 Unity 需另行安装。平台曲目元数据、音乐、封面、歌词及第三方软件仍归各自权利人所有。仓库不包含原地图、音乐文件、平台歌词、用户身份凭证或第三方素材包。
