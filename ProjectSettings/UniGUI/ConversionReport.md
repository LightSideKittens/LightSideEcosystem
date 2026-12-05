# uGUI → UniGUI conversion report

Assets: 5 · objects 397 → 397 · components 1339 → 1339 · renderers 278 → 278

## Lost (0)

## Pending (8)
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper/Sheet/Templates/a · Shadow: waits for shadow layers on images
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper/Sheet/Templates/b · Shadow: waits for shadow layers on images
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper/Sheet/Templates/x · Shadow: waits for shadow layers on images
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper/Sheet/Templates/y · Shadow: waits for shadow layers on images
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper/Sheet/Templates/lt · Shadow: waits for shadow layers on images
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper/Sheet/Templates/space · Shadow: waits for shadow layers on images
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper/Sheet/Templates/e · Shadow: waits for shadow layers on images
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper/Sheet/Templates/esc · Shadow: waits for shadow layers on images

## Blocked (93)
- `Assets/__InteropScrollProbe/ChatCanvas.prefab` · ChatCanvas · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'UniText' (UniText), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` · Dropdown (UniText) · Image: kept as uGUI: UniTextDropdown on 'Dropdown (UniText)', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` · Dropdown (UniText)/Blocker · Button: kept as uGUI: UniTextDropdown on 'Dropdown (UniText)', which stays as it is, holds it in 'blockerTemplate' typed Button
- `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` · Dropdown (UniText)/Template/Viewport/Content/Item · Toggle: kept as uGUI: UniTextDropdownItem on 'Item', which stays as it is, requires a Toggle
- `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` · Dropdown (UniText)/Blocker · Image: kept as uGUI: Button on 'Blocker', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` · Dropdown (UniText)/Template/Viewport/Content/Item/Item Background · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` · Dropdown (UniText)/Template/Viewport/Content/Item/Item Checkmark · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'graphic' typed Graphic
- `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` · Dropdown (UniText)/Template · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Item Background' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` · Dropdown (UniText)/Blocker · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Blocker' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Signup/Card/Password/Box/Reveal · Button: kept as uGUI: PasswordToggle on 'Reveal', which stays as it is, requires a Button
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/SendButton · Button: kept as uGUI: DemoChatController on 'Chat', which stays as it is, holds it in 'sendButton' typed Button
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages · ScrollRect: kept as uGUI: DemoChatController on 'Chat', which stays as it is, holds it in 'scrollRect' typed ScrollRect
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/BoldToggle · Toggle: kept as uGUI: UniTextEditable on 'Text (UniText)', which stays as it is, holds it in 'behaviors.items.Array.data[0].handlers.items.Array.data[0].boldToggle' typed Toggle
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/ItalicToggle · Toggle: kept as uGUI: UniTextEditable on 'Text (UniText)', which stays as it is, holds it in 'behaviors.items.Array.data[0].handlers.items.Array.data[0].italicToggle' typed Toggle
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/UnderlineToggle · Toggle: kept as uGUI: UniTextEditable on 'Text (UniText)', which stays as it is, holds it in 'behaviors.items.Array.data[0].handlers.items.Array.data[0].underlineToggle' typed Toggle
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/ColorButton · Button: kept as uGUI: UniTextEditable on 'Text (UniText)', which stays as it is, holds it in 'behaviors.items.Array.data[0].handlers.items.Array.data[0].colorButton' typed Button
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/ColorButton/Color · Image: kept as uGUI: UniTextEditable on 'Text (UniText)', which stays as it is, holds it in 'behaviors.items.Array.data[0].handlers.items.Array.data[0].paletteIcon' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper/Article/Scrollbar · Scrollbar: kept as uGUI: UniTextDocumentView on 'View', which stays as it is, holds it in 'verticalScrollbar' typed Scrollbar
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper/Formulas/Scrollbar · Scrollbar: kept as uGUI: UniTextDocumentView on 'View', which stays as it is, holds it in 'verticalScrollbar' typed Scrollbar
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper/Tables/Scrollbar · Scrollbar: kept as uGUI: UniTextDocumentView on 'View', which stays as it is, holds it in 'verticalScrollbar' typed Scrollbar
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper/Huge/Scrollbar · Scrollbar: kept as uGUI: UniTextDocumentView on 'View', which stays as it is, holds it in 'verticalScrollbar' typed Scrollbar
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Signup/Card/Password/Box/Reveal · Image: kept as uGUI: Button on 'Reveal', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card/Country/Country · Image: kept as uGUI: UniTextDropdown on 'Country', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card/Country/Country/Blocker · Button: kept as uGUI: UniTextDropdown on 'Country', which stays as it is, holds it in 'blockerTemplate' typed Button
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card/Country/Country/Template/Viewport/Content/Item · Toggle: kept as uGUI: UniTextDropdownItem on 'Item', which stays as it is, requires a Toggle
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Dish · Image: kept as uGUI: UniTextDropdown on 'Dish', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Dish/Blocker · Button: kept as uGUI: UniTextDropdown on 'Dish', which stays as it is, holds it in 'blockerTemplate' typed Button
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Dish/Template/Viewport/Content/Item · Toggle: kept as uGUI: UniTextDropdownItem on 'Item', which stays as it is, requires a Toggle
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Extra · Image: kept as uGUI: UniTextDropdown on 'Extra', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Extra/Blocker · Button: kept as uGUI: UniTextDropdown on 'Extra', which stays as it is, holds it in 'blockerTemplate' typed Button
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Extra/Template/Viewport/Content/Item · Toggle: kept as uGUI: UniTextDropdownItem on 'Item', which stays as it is, requires a Toggle
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/When · Image: kept as uGUI: UniTextDropdown on 'When', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/When/Blocker · Button: kept as uGUI: UniTextDropdown on 'When', which stays as it is, holds it in 'blockerTemplate' typed Button
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/When/Template/Viewport/Content/Item · Toggle: kept as uGUI: UniTextDropdownItem on 'Item', which stays as it is, requires a Toggle
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/SendButton/Back · Image: kept as uGUI: Button on 'SendButton', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Scrollbar · Scrollbar: kept as uGUI: ScrollRect on 'Messages', which stays as it is, holds it in 'm_VerticalScrollbar' typed Scrollbar
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/BoldToggle · Image: kept as uGUI: Toggle on 'BoldToggle', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/BoldToggle/On · Image: kept as uGUI: Toggle on 'BoldToggle', which stays as it is, holds it in 'graphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/ItalicToggle · Image: kept as uGUI: Toggle on 'ItalicToggle', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/ItalicToggle/On · Image: kept as uGUI: Toggle on 'ItalicToggle', which stays as it is, holds it in 'graphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/UnderlineToggle · Image: kept as uGUI: Toggle on 'UnderlineToggle', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/UnderlineToggle/On · Image: kept as uGUI: Toggle on 'UnderlineToggle', which stays as it is, holds it in 'graphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Composer/Tools/ColorButton · Image: kept as uGUI: Button on 'ColorButton', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper/Article/Scrollbar/Sliding Area/Handle · Image: kept as uGUI: Scrollbar on 'Scrollbar', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper/Formulas/Scrollbar/Sliding Area/Handle · Image: kept as uGUI: Scrollbar on 'Scrollbar', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper/Tables/Scrollbar/Sliding Area/Handle · Image: kept as uGUI: Scrollbar on 'Scrollbar', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper/Huge/Scrollbar/Sliding Area/Handle · Image: kept as uGUI: Scrollbar on 'Scrollbar', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card/Country/Country/Blocker · Image: kept as uGUI: Button on 'Blocker', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card/Country/Country/Template/Viewport/Content/Item/Item Background · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card/Country/Country/Template/Viewport/Content/Item/Item Checkmark · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'graphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Dish/Blocker · Image: kept as uGUI: Button on 'Blocker', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Dish/Template/Viewport/Content/Item/Item Background · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Dish/Template/Viewport/Content/Item/Item Checkmark · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'graphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Extra/Blocker · Image: kept as uGUI: Button on 'Blocker', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Extra/Template/Viewport/Content/Item/Item Background · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Extra/Template/Viewport/Content/Item/Item Checkmark · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'graphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/When/Blocker · Image: kept as uGUI: Button on 'Blocker', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/When/Template/Viewport/Content/Item/Item Background · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/When/Template/Viewport/Content/Item/Item Checkmark · Image: kept as uGUI: Toggle on 'Item', which stays as it is, holds it in 'graphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Scrollbar/Sliding Area/Handle · Image: kept as uGUI: Scrollbar on 'Scrollbar', which stays as it is, holds it in 'm_TargetGraphic' typed Graphic
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Content' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card/Country/Country/Template · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Item Background' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card/Country/Country/Blocker · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Blocker' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Dish/Template · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Item Background' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Dish/Blocker · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Blocker' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Extra/Template · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Item Background' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/Extra/Blocker · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Blocker' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/When/Template · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Item Background' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper/Sheet/When/Blocker · GraphicRaycaster: kept as uGUI: its canvas keeps the uGUI graphic 'Blocker' (Image), which the pointer reaches through it
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Motion/Dialogue · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/LeftMessage · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/LeftMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/LeftMessage/Sub_Message · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/LeftMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/LeftMessage/Sub_Message/Content · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/LeftMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/LeftMessage/Sub_Message/Content · Image: authored in 'Assets/UniText_MySpace/WebGLShowcase/LeftMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/RightMessage · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/RightMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/RightMessage/Sub_Message · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/RightMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/RightMessage/Sub_Message/Content · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/RightMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/RightMessage/Sub_Message/Content · Image: authored in 'Assets/UniText_MySpace/WebGLShowcase/RightMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/LeftMessage · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/LeftMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/LeftMessage/Sub_Message · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/LeftMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/LeftMessage/Sub_Message/Content · VerticalLayoutGroup: authored in 'Assets/UniText_MySpace/WebGLShowcase/LeftMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Chat/Chat/Messages/Viewport/Content/LeftMessage/Sub_Message/Content · Image: authored in 'Assets/UniText_MySpace/WebGLShowcase/LeftMessage.prefab', which this run does not convert
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Document/Paper · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Typography/Variable/Paper · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Typography/Features/Paper · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Typography/Case/Paper · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Typography/Spacing/Paper · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Signup/Card · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Checkout/Card · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Forms/Profile/Card · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Order/Paper · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand
- `Assets/__InteropScrollProbe/Showcase.unity` · Canvas/Media/Prompts/Paper · WidthLimit: derives from UnityEngine.EventSystems.UIBehaviour: its code decides its meaning; port it by hand

## Code (0)

## Assets

| Asset | Objects | Components | Renderers | Result |
|---|---|---|---|---|
| `Assets/__InteropScrollProbe/ChatCanvas.prefab` | 17 → 17 | 56 → 56 | 9 → 9 | unchanged |
| `Assets/__InteropScrollProbe/Dropdown (UniText).prefab` | 14 → 14 | 48 → 48 | 10 → 10 | unchanged |
| `Assets/__InteropScrollProbe/Showcase.unity` | 357 → 357 | 1209 → 1209 | 256 → 256 | unchanged |
