# Photo textures used by the Acrophobia level

Everything in this folder is **CC0 (public domain)**: free to use, change and share, with no credit
required. We credit the sources anyway.

| File | Source | Used for |
|---|---|---|
| `Sky_Kloofendal.jpg` | Poly Haven, "Kloofendal 48d Partly Cloudy (Pure Sky)" HDRI: https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky | The sky, and the reflections in glass |
| `Facade001.jpg`, `Facade006.jpg`, `Facade018A.jpg`, `Facade019A.jpg`, `Facade020A.jpg` | ambientCG: https://ambientcg.com (asset names as the file names) | Building fronts |
| `Road007.jpg` | ambientCG | Streets |
| `Concrete034.jpg`, `Concrete034_Normal.jpg` | ambientCG | The tower's slabs and columns, pavements, roofs |
| `ScaffoldBoard.jpg`, `ScaffoldBoard_Normal.jpg` | ambientCG, `Planks037A` | The plank |
| `DiamondPlate008A.jpg`, `DiamondPlate008A_Normal.jpg` | ambientCG | The hoist floor |
| `CorrugatedSteel007A.jpg`, `CorrugatedSteel007A_Normal.jpg` | ambientCG | Hoist panels, containers, roof plant |

Changes we made:

- **Sky:** the 4K HDR was tone-mapped to an ordinary 8-bit JPG (the Quest does not need the HDR).
- **ScaffoldBoard:** one board cut out of the `Planks037A` floor texture and brightened.
- **CorrugatedSteel007A:** colour removed, so the material's tint decides the paint colour.
- The other files are the 1K JPG downloads, unchanged.

Import settings (wrap mode, normal map, size) are set by the level builder
(`Editor/AcrophobiaLevelBuilder.cs`, method `Art`), so nobody has to set them by hand.
