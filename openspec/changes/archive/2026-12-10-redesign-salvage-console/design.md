## Context
策划案第 10、11 章要求保留装配预览、比较、状态反馈和清晰的低多边形轮廓。
## Goals / Non-Goals
覆盖现有桌面入口，保留输入映射、部件预览及存档兼容。头显适配另有变更。
## Decisions
使用石油蓝底、暖白文字与琥珀选态。船坞、仓储、虫洞、返航插画按内容路由；标题与实时数据独立绘制。基地两侧工具区保留中央装配空间。飞行中将舰况、航标、货舱与武器分置屏幕边缘，按需展开操作说明。事件展示比较，结算强调实际返回与损失。
## Risks / Trade-offs
以现有逻辑分辨率缩放并保留溢出滚动。装饰图不得接收鼠标事件。

## 美术资源
内置 ImageGen 生成两张无文字图集，保存在 Assets/RiftRivet/Resources/Interface。SalvageAtlas.png 按横条取景，InstrumentAtlas.png 上下分别展示舰况与货舱。生成提示如下。

Stylized-concept art atlas for a low-poly space salvage game's interface. Landscape canvas with exactly four equal horizontal panoramic strips stacked flush, edge to edge. No margins, text, typography, numbers, borders, charts or UI mockup. Each strip is a different cinematic scene, strong angular faceted forms, handsome retro screen-printed space-poster art, muted petroleum blue and warm ivory with amber hazard orange highlights and hard black shadows. Top quarter: industrial orbital drydock, gantry crane holding a compact ivory and orange salvage ship. Second quarter: orbital logistics depot with vividly lit stacked cargo and mineral canisters. Third quarter: tiny scavenger ship approaching a luminous turquoise broken ring gate in dark deep space. Bottom quarter: salvage tug bringing ore home at sunrise backlit at a station docking bay. Compose main silhouettes in RIGHT half, LEFT half dark atmospheric negative space for live game titles. Clear, simple shapes readable at small banner size.

Single production texture atlas, landscape 3:2, exactly two equal horizontal rows touching without margins, each row a 3:1 wide finished illustrated space salvager's physical instrument housing shown perfectly front-on orthographic. Entire rows filled edge to edge. Designed for a sophisticated low-poly industrial sci-fi game, clean polygonal hand-painted hard-surface shading, crisp technical shapes like a high-end animated movie prop. Dark near-black oil blue metal, ivory ceramic, glowing turquoise pilot lights, small worn hazard-yellow stripes. Top panel: rightmost quarter a beautiful isometric small ivory and orange space salvage ship diagnostic hologram suspended in a round inset well, simple recognisable silhouette. Bottom panel: rightmost quarter a small cargo canister of glowing amber ore, surrounded by recessed angular cargo rack. On BOTH panels keep left 68% entirely flat midnight-blue nearly black slate, unadorned clear rectangular space for live data. Thin asymmetric chamfered blue-black metal perimeter and a few recessed screws, small yellow caution chevrons at bottom right. No text, no numbers, no lettering, no bars, no diagrams in the left area, no simulated readouts, no outer background. Both left regions extremely dark, prevent clutter. Each row a distinct single assembled instrument; practical robust aviation design, unambiguous shapes at small size.
