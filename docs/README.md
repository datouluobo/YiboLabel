# YiboLabel 文档索引

> 状态：当前文档地图。
> 用途：查阅任何设计或规则文档前，先从这里确认文档职责。

仓库文档分为当前产品/设计规则、远期参考和验证记录。优先使用当前规则文档；历史验证记录只用于追溯技术判断。

## 根文档

| 文件 | 状态 | 用途 |
| --- | --- | --- |
| [README.md](E:/Program/YiboLabel/README.md) | 当前 | 项目概览、启动命令、打印探针和详细文档入口。 |
| [PRODUCT.md](E:/Program/YiboLabel/PRODUCT.md) | 当前 | 产品定位、设计原则和反参考。 |
| [AGENTS.md](E:/Program/YiboLabel/AGENTS.md) | 当前 | 自动化编码工作的仓库操作规则。 |
| [src/YiboLabel.App/ClientApp/README.md](E:/Program/YiboLabel/src/YiboLabel.App/ClientApp/README.md) | 当前 | 前端工作区命令和目录说明。 |

## 当前产品与设计规则

| 文件 | 状态 | 用途 |
| --- | --- | --- |
| [export-design.md](E:/Program/YiboLabel/docs/export-design.md) | 当前 | 导出格式、保存对话框、渲染模式和桌面桥接规则。 |
| [layer-order.md](E:/Program/YiboLabel/docs/layer-order.md) | 当前 | 元素顺序、锁定、隐藏、重叠提醒和图层规范化规则。 |
| [print-backend-roadmap.md](E:/Program/YiboLabel/docs/print-backend-roadmap.md) | 当前路线 | 0.9.x 到 1.x 的打印后端重构、系统打印接入和特殊标签机适配路线。 |
| [print-workflow.md](E:/Program/YiboLabel/docs/print-workflow.md) | 当前 | 顶栏打印链路、文档规格、打印校准、打印检查和当次输出参数。 |
| [template-draft-exit.md](E:/Program/YiboLabel/docs/template-draft-exit.md) | 当前 | 模板、草稿、保存、关闭标签和退出确认规则。 |
| [template-lexicon-design.md](E:/Program/YiboLabel/docs/template-lexicon-design.md) | 当前 | 模板、词库文件夹、条目应用和编辑填充规则。 |
| [template-left-sidebar-tabs.md](E:/Program/YiboLabel/docs/template-left-sidebar-tabs.md) | 当前 | 左侧栏标签的信息架构、布局边界和交互规则。 |
| [template-management.md](E:/Program/YiboLabel/docs/template-management.md) | 当前 | 模板/草稿边界、本地模板行为、API 规则和验收标准。 |
| [visual-feedback-system.md](E:/Program/YiboLabel/docs/visual-feedback-system.md) | 当前 | 成功、提醒、错误、聚焦、预览标注和可复用反馈模式。 |

## 软件演示

| 文件 | 状态 | 用途 |
| --- | --- | --- |
| [software-demo-production-playbook.md](E:/Program/YiboLabel/docs/software-demo-production-playbook.md) | 当前流程模板 | 跨 Windows 程序复用的软件演示：隔离数据、可见状态机、OBS 录制与后期规范。 |
| [demo-scenarios/scene-template.md](E:/Program/YiboLabel/docs/demo-scenarios/scene-template.md) | 标准模板 | 新软件演示场景的脚本、真实鼠标、录制与发布验收模板。 |
| [demo-scenarios/01-template-to-pdf.md](E:/Program/YiboLabel/docs/demo-scenarios/01-template-to-pdf.md) | 当前 | 约 20 秒的模板打开、内容修改、实时预览和 PDF 导出闭环。 |
| [demo-scenarios/02-build-template-to-system-pdf.md](E:/Program/YiboLabel/docs/demo-scenarios/02-build-template-to-system-pdf.md) | 当前 | 从空白画布制作精品咖啡标签并在编辑完成时收束的演示脚本。 |

## 远期参考

| 文件 | 状态 | 用途 |
| --- | --- | --- |
| [archived-element-group-binding-design.md](E:/Program/YiboLabel/docs/archived-element-group-binding-design.md) | 历史归档 | 旧元素绑定分组、小弹窗候选过滤和未来数据驱动参考。 |
| [template-lexicon-actions-ux.md](E:/Program/YiboLabel/docs/template-lexicon-actions-ux.md) | 历史归档 | 旧词库绑定、应用、拖放和撤回动作 UX。 |
| [template-print-platform-roadmap.md](E:/Program/YiboLabel/docs/template-print-platform-roadmap.md) | 远期参考 | 1.x 平台化方向和替代方案比较；不属于当前 0.x 范围。 |

## 验证记录

| 文件 | 状态 | 用途 |
| --- | --- | --- |
| [notes/2026-07-04-printer-validation.md](E:/Program/YiboLabel/docs/notes/2026-07-04-printer-validation.md) | 当前验证记录 | 打印队列、直连 USB、厂商 DLL 和 PrintAgent 验证证据。 |
| [notes/probe-hello-40x30.tspl](E:/Program/YiboLabel/docs/notes/probe-hello-40x30.tspl) | 探针负载 | 打印验证记录引用的极小 TSPL 测试内容。 |

## 清理规则

Markdown 清理仍遵循仓库删除规则：先列出具体路径，再在明确确认后删除。
