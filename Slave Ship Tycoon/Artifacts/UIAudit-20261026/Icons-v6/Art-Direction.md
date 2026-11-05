# 현상금 버튼 기준 아이콘 시안

- 사용 도구: 내장 이미지 제작 도구. 새 도트 삽화 묶음을 만든 뒤 아래 프롬프트로 도트 밀도를 낮췄습니다.
- 스타일 기준: `Assets/SB/UI/InGame/Icons/BountyPursuit.png`.
- 편집 대상: 이전의 고밀도 아이콘 도안. 원본 현상금 버튼은 스타일 참고이며 수정 대상이 아닙니다.
- 산출물: `Source-Atlas.png`, 기능별 `Ui*.png`, `Atlas-Layout.json`.
- 시안만 갱신했으며 런타임 UI 연결은 하지 않았습니다.

## 최종 편집 프롬프트

EDIT IMAGE 1: reduce its pixel density substantially to MATCH IMAGE 2's coarse visible pixel scale. Image 1 is the icon atlas to replace, Image 2 is the EXACT pixel-density / outline / shading reference. The user rejects image 1 as too high resolution and too many tiny pixels. KEEP the twelve recognizable object subjects and restrained warm palette from image 1. REDRAW the subjects as AUTHENTIC 48x48 game sprites enlarged with nearest-neighbor integer pixel steps. Each icon must visibly read as about 40-48 logical pixels across, NOT 100-150 pixels. In this large output each smallest colored square should be approximately 7 to 9 output pixels wide. EXACT regular square pixel grid, every contour and shading step aligns to it. Larger blocky pixel outlines about 1-2 logical pixels thick, like Image 2. Use about 3-4 flat shades per material, absolutely NO dither, random grain, speckles, noisy texture, subpixel detail or smooth vector edges. Keep meaningful illustrated details such as hammer handle, book pages, ship rigging and folded sails, wooden cannon carriage and parchment roll; simplify tiny scratches into just a few broad pixel clusters. Do not simplify into flat abstract geometric symbols. No shiny gradients or bevel lighting. Transparent background, no labels. REPACK into EXACT 4 columns x 3 rows of equal SQUARE cells with at least 12 percent empty transparent padding on every side of each cell, no object crossing its own square cell boundary and no overlap between rows. Every icon fits fully inside its own square. Order and subjects identical to Image 1: shipwright tools, compass spellbook, fleet of sailing ships, recruitment parchment; hull repair, cannon, cannonballs powder pouch, wind sail; wheel and wind, red battle flag and crossed cannons, telescope and targeting cannonballs, treasure chest. The main change is COARSER, LOWER RESOLUTION PIXEL ART, with the same density as Image 2.

## 포장과 화면 확인

이미지의 투명한 분리 영역을 따라 각 아이콘을 추출했습니다. 그림 자체는 다시 그리거나 채색하지 않았습니다. 큰 원본 도안만으로 밀도를 판단하지 않도록 `Proposal/Icon-Revision-v6.png`와 독립 UI 시안에서 실제 표시 크기를 확인합니다. 목업의 누락 이미지·레이아웃 넘침·스크립트 오류가 없는지 확인했습니다. 스타일 적합성은 사용자 검토 전입니다.
