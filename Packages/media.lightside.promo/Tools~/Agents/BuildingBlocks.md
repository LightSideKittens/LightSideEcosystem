# LightSide Promo: building blocks for authors

For films, captures and tutorials made from the packages.

| You need | Use | Contract to respect |
| --- | --- | --- |
| Render a film frame by frame at a fixed rate | `FilmRenderer.Frames` | |
| Compose a slide at any time | `Reel.Seek`, `Slide` | A slide depends on the time alone |
| Play a pointer over a UI | `PointerTimeline` | |
| Pick successive options along a row in a GUI section | `GuiSection.RowPart`, `Switch.Labels`, `Switch.PoseLabels` | Build the pointer after magnification and before reading click times. |
| Build a promo scene in code | `PromoRig.Create`, `AddSlide` | |
| Record the takes of the open reel from a window | `WindowTakeRecorder.Record` | |
