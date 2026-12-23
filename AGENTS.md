# 工程约束

该文件是当前仓库下唯一的项目约束；开工前必读 `AGENTS.local.md`（本机专属内容，不入库，模板 `AGENTS.local.example.md`），缺失时先询问用户。

## 代码

- .NET 8 / C# 12 现代特性，集合表达式、模式匹配、record、FrozenDictionary、主构造函数；file-scoped namespace、可空标注、PascalCase 成员、camelCase 局部变量、显式 `StringComparison`，不为旧语法让路。
- 不写任何注释与 docstring。
- 不保留旧代码、兼容层与迁移逻辑，允许破坏性变更。
- 未经允许，禁止参考非官方Mod、旧实现以及历史提交；禁止浏览除本工作区和 `AGENTS.local.md` 所提及目录外的内容。如有必要，请向用户发起请求。
- 跨平台（Linux / macOS / Windows），不依赖单一操作系统。
- 功能实现禁止采取绕弯子的方式、取巧手段、技术怪癖，必须严格走正规途径。
- 优先借助 `roslyn-codelens-mcp` MCP检索和开发.NET代码，若缺失则跳过。

## 宿主

- 宿主程序集已 publicize，直接访问其类型与成员，不用反射；API 签名、字段与行为以游戏源码为准。
- 只用宿主公开的扩展面，服务走 `PluginServiceProvider.GetService<T>()`，钩子走 `ISimpleHookService.RegisterHook`，网络走 `IGameNetwork`，设置走 `ISettingsService.RegisterSetting` + `BaseSetting<T>.CreateUI`，文本走 `TextManager`，UI 与数据访问用宿主既有类型与机制；能用 Hook/回调修补就不打 Harmony 补丁，宿主没有现成能力优先考虑引入主流、稳定的nuget包。
- 不把功能架在宿主之外的运行时，例如外部进程、内嵌浏览器、脚本引擎、本地服务器与套接字、P/Invoke、运行时加载程序集与动态生成代码一律不许使用。
- 不写宿主全局状态、不改宿主 UI 与行为，卸载后不留残留。
- 宿主以可回收加载上下文加载插件，任何被宿主或其他插件遗留的强引用都会导致未能完整卸载。不过，注册进宿主、插件服务的项（控制台命令、Hook、网络 Handler、注册器等）请勿手动注销，它们会随服务释放一并清理。

## 质量

- 对于问题修复，需不断追溯根因并反复审计，避免治标不治本，不得破坏工程的可维护性。
- 降低代码鲁棒性，期望程序必然跑通。
- 对部分功能进行快速Tests、Benchmark，只有涉及到大改动才全量测试。
- 改完跑 `dotnet build`，到 0 警告 0 错误并报告即止，不部署、不启停宿主程序。

## 提交

- 每完成一批完整的改动立即在当前分支下提交，不推送。
- 每次任务彻底处理完毕（构建通过、改动收尾）后自动提交，不必等用户要求。
- 每批涉及内容包的改动先递增版本号，`ContentPackage/filelist.xml` 的 `modversion`（`x.x.x`，主、次、修订，升哪一位由改动本身决定）；无关改动不递增版本。
- 提交message首行`[新版本号] <类型>: <摘要>`，正文逐行列出本批改动。
