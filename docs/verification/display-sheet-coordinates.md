# P1-03 · Composed display coordinates

At [a6b9585](https://github.com/Drewlized/Godview/commit/a6b9585d26ce30c976b06d34aaabbf2460962de8), the full-display compositor reports each panel's exact image rectangle alongside its physical desktop origin and size. Live views also report the pointer's approximate composite pixel position when it lies on a selected display. Letterbox margins are explicitly outside the display.

The mapping accounts for negative origins, portrait panels, scaling and cell offsets. A downsampled image pixel may cover more than one physical pixel.

The Release build passed without warnings. Nine geometry checks passed, and the production compositor test verified rendered colors, gutters and coordinate metadata on two synthetic displays. Physical mixed-DPI displays and visual-model localization remain unverified.
