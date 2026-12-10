## Context
旧客户端为 0.3.7。此前主视觉集中在窄幅标题图，目录仍逐行使用实底按钮。
## Decisions
以金属边缘和网格屏面承载主要工作区，次要列表平铺在共享屏面上。七个设施使用实物图标并保留中文名称。发布新版本以便识别入口。
## Risks / Trade-offs
使用固定边宽缩放，确保窄面板的图案与按钮可读。独立客户端使用临时验收档案。

## 美术交付
内置 ImageGen 生成控制台外壳和设施图标，项目文件为 Assets/RiftRivet/Resources/Interface/ConsoleShell.png 与 FacilityIcons.png。最终提示词如下。

Production UI asset, one front-on orthographic game HUD portrait industrial shipyard instrument chassis, 2:3 portrait ratio, one entire isolated console frame filling whole image border-to-border. Low-poly hard surface cel painted metal, muted gunmetal blue and ivory steel, mustard hazard yellow. Form language has uneven chamfers, bolted corners, edge wear, quiet dark metal inset central screen occupying 88% width and 90% height, fine ghosted blueprint grid and very faint diagonal technical etchings in center. Top 4 percent and bottom 5 percent are detailed edge trim, left and right 4 percent slim side rails with shallow stamped recess. Subtle cyan indicator near upper left, short worn yellow diagonal hazard stripes lower right. NO writing, NO glyphs, NO content in the screen, no other panels, no knobs, no glow bloom, no drop shadow. Precise readable mature industrial science-fiction game art. UI copy is drawn by engine inside.

A game UI icon atlas on TRANSPARENT background, exactly eight isolated large readable low-poly solid 3D equipment miniature icons arranged on a precise 4 column by 2 row evenly spaced grid, landscape aspect ratio 2:1. Each miniature centered in its own equal square cell with generous padding and no touching, consistent isometric angle, ivory painted industrial steel, orange tool accents and teal luminous details, graphic silhouettes readable at 36px. FIRST ROW FROM LEFT: crossed open wrench and screwdriver; rolled blue engineering blueprint with white ship sketch; orange rectangular cargo crate; microscope with a luminous teal specimen. SECOND ROW FROM LEFT: metallic mission clipboard with three checkmarks; round miniature cyan wormhole portal tilted to camera; ivory orange miniature spaceship on a low turntable display pedestal; orange navigation beacon antenna. Isolated equipment item cutout illustrations only, NO plates, NO background, NO text, no labels, no cell borders.
