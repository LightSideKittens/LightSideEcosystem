# Document import report

Assets: 1 · objects 10 → 10 · components 34 → 34 · renderers 8 → 8

| Mapping | Converted |
|---|---|
| document → prefab | 1 |

## Lost (6)
- `Assets/InteropFigma/Card.prefab` · Assets/InteropFigma/Card.figma.json · node 0:2 · page 'Page 2': the import reads the first page; save another page as a snapshot of its own
- `Assets/InteropFigma/Card.prefab` · Assets/InteropFigma/Card.figma.json · node 1:2 · layer blur on 'Card': not carried
- `Assets/InteropFigma/Card.prefab` · Assets/InteropFigma/Card.figma.json · node 1:4 · gradient linear fill of 'Hero': not carried yet; the fill draws its top solid paint
- `Assets/InteropFigma/Card.prefab` · Assets/InteropFigma/Card.figma.json · node 1:7 · instance 'Buy': it imports as a copy of its component; components as nested prefabs are not carried yet
- `Assets/InteropFigma/Card.prefab` · Assets/InteropFigma/Card.figma.json · node 1:9 · vector 'Icon': vector shapes are not carried; an empty box keeps its place: export it as SVG and import that into it
- `Assets/InteropFigma/Card.prefab` · Assets/InteropFigma/Card.figma.json · fonts Inter: text uses the project's UniText font stack

## Pending (0)

## Blocked (0)

## Code (0)

## Assets

| Asset | Objects | Components | Renderers | Result |
|---|---|---|---|---|
| `Assets/InteropFigma/Card.prefab` | 10 nodes → 10 | 34 → 34 | 8 → 8 | converted |
