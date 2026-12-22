# 岁暮音乐 · NekoMusicForVRchat

Unity 2022.3.22f1 / VRChat Worlds SDK 3.10.7 / UdonSharp。首版面向 Windows，提供世界空间 KTV 点歌屏。

本程序接入 Neko歌姬计划 API，API 技术来源：Neko歌姬计划。

[完整独立源码](https://github.com/creeperCN/NekoMusicForVRchat) · [平台文档](https://github.com/FantasyNetworkCN/NekoMusicDocs) · [API 使用协议](https://github.com/FantasyNetworkCN/NekoMusicDocs/blob/main/LICENSE)

## 使用范围

- 在「全库搜索」每次点击输入框都会重置网址前缀，移动时会退出编辑并清空关键词。请站定后点击输入框，在末尾输入歌名、歌手、拼音、歌词或编号，回车或点「搜索」。每次提交实时请求 NekoMusic，最多返回 50 条，每页 5 首。每人单独浏览，禁播结果置灰。两次请求需间隔约 5 秒，歌词下载也可能延迟搜索。点击「精选」可重置输入、查看预置的 18 首。
- 顶部语言按钮可在自动、简体中文、繁體中文、English、日本語、Español、한국어之间循环。自动模式跟随 VRChat，其他语言回退英文。手动选择仅在本次实例内对自己生效。歌名、歌手、点歌人和歌词保留原文。韩文显示依赖客户端补字。
- 全房共享最多 16 首（含当前歌曲），同曲去重。点歌人来自请求发起者的 VRChat 昵称。队列所有者处理请求、切歌、暂停和时间同步。拖动进度条可预览时间，停止拖动约 0.28 秒后同步跳转。切歌需要在 3 秒内再次点击确认，换曲时显示歌名和点歌人。
- 音量滑杆、沉浸声和重试只影响本机。默认以房间音箱播放，开启沉浸声后改为立体声，离开音箱 2 至 7 米范围时逐渐衰减至静音。
- 按本地播放时间显示歌词。支持 Neko 逐字或逐词时间戳、单时间标签 LRC、纯音乐提示。若缺少可靠的逐词宽度或时间数据则按行显示。五行平滑滚动，当前行逐字点亮，前后行渐虚。拖动进度可以在同一句中回退。切到已点列表后，点击搜索框会返回上次的搜索页。
- 搜索关键词通过 GET 网址发送到 ESA，可能出现在访问日志中。不要输入隐私信息。点歌人昵称只在实例内同步。ESA 在播放时获取平台返回的同源 MP3 路径，经 302 由用户直接访问 music.nekocore.cn。公开实例上线前确认域名配置、音乐及歌词使用权。
- 验证范围为 Unity Windows 目标编译、预制件绑定、编辑器模拟滑杆拖动、搜索和歌词渲染。仍需在 VRChat 双客户端验证 AVPro MP3 音频、加入同步、移交所有权、切歌和域名权限。Unity 编辑器无法代替 AVPro 实机验证。

## 实时搜索服务

- 将 tools/ktv/edge.mjs 作为独立 ES Module 边缘函数部署，绑定 HTTPS 路由 /live/ktv/*。原地图共用现有 ESA 函数，仅将该模块的 ktv 函数接入此子路径。请在 KtvBuilder.cs 修改 Gateway 为自己的路由并重新生成预制件。执行 node tools/ktv/edge.test.mjs 可离线验证接口。
- GET /live/ktv/search?q=关键词 会转为匿名 POST /api/music/search。GET /live/ktv/play/59637.mp3 只请求对应 ID 的文件接口并重定向到已核对的 MP3。没有跨房间的可变播放槽位。
- VRChat 无法在运行时由字符串创建 VRCUrl。KtvSceneProcessor 在打包场景副本中展开 1 至 80000 的播放、详情和封面地址。搜索本身不按此范围筛选。超出范围的结果显示「需更新」，届时提高 MaxId 并重新构建。保留 Assets/Editor 下的构建脚本。运行时内存开销需实机评估。

## 安装

1. 使用已有的 VRChat Worlds 工程，在 Unity 关闭时合并本仓库的 Assets 目录。保留所有 .meta 文件。工具脚本可以留在仓库中。
2. 本软件使用小米 MiSans 字体。先阅读[小米 MiSans 官方许可](https://hyperos.mi.com/font/zh/download/)。同意后，在 PowerShell 7 执行下列命令并将路径改成 Unity 工程根目录。脚本从小米官网下载并校验原版 Medium，安装到 Assets/Ktv/MiSans-Medium.ttf。开发者的缓存目录可用 -Cache 指定。仓库不提供字体副本。

   ~~~powershell
   ./tools/ktv/install-font.ps1 -AcceptMiSansLicense -Project 'D:\Worlds\MyWorld'
   ~~~

3. 打开 Unity，将 Assets/Ktv/Suimu.prefab 拖入有 VRC Scene Descriptor 的场景。屏幕宽约 2.88 米，朝向本地负 Z。也可执行 New Year Eve → KTV → Rebuild music screen 自动安装或重建。若场景含 KTV screen 锚点，将按原地图的墙面方向定位。保存场景。
4. 允许外部网址访问，按需在世界设置中添加 ESA 主机和 music.nekocore.cn。先在私有房间验证。编辑器测试入口为 KtvCheck.Preview，需已有预制件。KtvCheck.Run 与 KtvBuilder.Batch 专用于原地图的批量场景集成，会保存主场景。

## 更新精选曲目（不影响全库搜索）

在同意 Neko歌姬计划 API 协议并确认有权使用曲目的前提下，以 PowerShell 7 运行下列命令。独立仓库按仓库内 Assets 更新，地图仓库按 NewYearEve/Assets 更新。将更新后的 catalog.json 同步到 Unity 项目后执行重建菜单。脚本用匿名搜索及文件解析接口，筛选允许播放且平台返回标准同源 MP3 路径的结果，不保存音频或平台歌词。整表替换前请核对搜索结果，保留原版本以便回退。

~~~powershell
./tools/ktv/catalog.ps1 -Queries '新年','纯音乐' -PerQuery 3
~~~

## 许可和素材

- 本仓库自主编写的 KTV 源码采用 GNU AGPL-3.0-only，见公开仓库 LICENSE。采用独立实现，交互参考 [NekoMusicForPc](https://github.com/FantasyNetworkCN/NekoMusicForPc)。平台 API 另有强制开源、署名及非商业使用条件，商业接入需事先取得书面许可。
- [MiSans Medium](https://hyperos.mi.com/font/zh/download/) 来自小米，按原许可嵌入，未改编，不得单独再分发。tools/ktv/MiSans.import 仅含 Unity 导入参数和引用 GUID。圆角贴图和深色渐变背景由 KtvBuilder 生成。SoftLyrics.shader 只对非当前行的字体纹理做模糊处理。
- VRChat SDK 和 Unity 需另行安装。平台曲目元数据、音乐、封面、歌词及第三方软件仍归各自权利人所有。仓库不包含原地图、音乐文件、平台歌词、用户身份凭证或第三方素材包。

## 网易云搜索（实验功能）

当前 Unity 点歌台只提供 NekoMusic 搜索。以下保留旧版实验服务的说明，部署点歌台无需安装或配置这些服务。

### 配置搜索服务

1. 在受控的 Node.js 服务器安装 [网易云官方 CLI](https://github.com/NetEase/skills)，用独立服务账户运行 ncm-cli configure 和 ncm-cli login。请先核实应用权限和使用范围。密钥及登录信息仅留在服务器。已暴露的凭据应先撤销并换新。
2. 用 ncm-cli search song --keyword "晴天" 确认返回格式。已用官方 CLI 0.1.7 和授权账号验证 data.records，优先读取 fullArtists，跳过标为私有或不可见的曲目。另支持 songs、songList 或 list 数组，duration、durationMs、dt 按毫秒解析，seconds 按秒解析。格式不兼容时检查 songsFromCli，服务会返回 503。不要把包含账号或授权信息的输出提交到仓库。
3. 设置独立的随机服务令牌 NCM_SEARCH_TOKEN，至少 32 字符。Windows 还需设置 NCM_CLI_JS 指向官方包的 dist/index.js。执行 node tools/ktv/netease.mjs，监听 127.0.0.1:8789。通过 HTTPS 反向代理仅转发 POST /search。单进程限制为每秒最多一次，执行期间不并发。
4. 在 [ESA 函数变量](https://help.aliyun.com/zh/edge-security-acceleration/esa/user-guide/function-variable) 配置 NCM_SEARCH_URL 为完整 HTTPS 搜索地址，NCM_SEARCH_TOKEN 使用加密变量，与服务端一致。发布包含 /live/ktv/netease 的版本。未配置时该接口返回 503，原搜索和播放仍可用。
5. 执行 node tools/ktv/edge.test.mjs 做离线验证。配置 CLI 后执行 node tools/ktv/netease.live.mjs 可用当前账号实测《拜新年》，程序临时启动本机搜索服务，查询两个平台并读取匹配音频的前 64 字节，不需要公网地址。上线前用真实关键词检查点播、版本错配、无结果与限流提示，再在 VRChat 验证同步。

### ESA CLI 独立验证

在 tools/ktv/esa 目录使用 [阿里云 ESA CLI](https://github.com/aliyun/alibabacloud-esa-cli) 1.0.14。esa.jsonc 只面向独立验证项目 nye-ktv-netease，使用其他账号时先改成自己的项目名。运行 esa-cli dev 后访问 http://localhost:18783/health。部署测试环境使用 esa-cli deploy --environment staging --no-preview，再用 esa-cli deployments list 检查版本。此入口只处理 /health 与 /live/ktv/netease，不能替换现有综合函数。configured 仅表示两个变量有值，实际可用性需以带关键词的搜索结果判断。

CLI 1.0.14 的边缘打包器无法解析 node:child_process。tools/ktv/region 提供独立 Node.js 20 服务的构建和验证工具。Windows 下执行 tools/ktv/region/build.ps1 -OutputDirectory D:/VRCmap-Assets/Ktv/esa-node-test/packages，解压输出的 ZIP 后执行 npm run check 验证能否执行 CLI 子进程。此检查使用空临时目录，不需要登录。构建包不含登录数据，不要将它作为 ESA 静态资源上传。

实际运行需要支持子进程的 Node.js 环境和该环境下单独完成的网易云授权。用 node node_modules/@music163/ncm-cli/dist/index.js configure 和 login 在目标运行环境执行官方授权。授权配置需在实例更替后仍可用。设置 NCM_SEARCH_TOKEN 后运行 npm start，默认监听 127.0.0.1:8789，可用 HOST、PORT 调整。仅向 ESA 提供受保护的 HTTPS 搜索接口。在未验证运行时、授权持久化与真实查询前保留预发布隔离，不绑定生产路由。

## 可选房间灯带

默认隐藏「灯光」入口。需要联动时，在常驻对象上添加 KaraokeLights，绑定点歌屏的 KtvDeck、房间 MeshRenderer 和初始关闭的 [AudioLink 3.1.2](https://github.com/llealloo/audiolink/releases/tag/3.1.2) 预制件。把 AudioLink 音源设为 deck.speaker，关闭自带的 AudioLinkInput。用本地房间逻辑在出门时将 deck.speaker.mute 设为 true，进门时恢复为 false。分析器只在房内播放并开启律动时工作，关闭前会短暂淡出。

房间着色器声明默认值为 (0,0,0,0) 的 Vector 属性 _KtvLights，引入 Assets/Ktv/KtvStrip.cginc，在灯带像素且 _KtvLights.w > 0.5 时调用 KtvStrip(世界坐标, 原色)。亮度默认 65%，柔和模式默认开启。灯光设置仅对本机生效。
