<div align="center">
  <img src="docs/logo.png" width="96" alt="DL2 Item Spawner" />
  <h1>DL2 Item Spawner</h1>
  <p>Portable item spawner for Dying Light 2.</p>

  <p>
    <a href="https://github.com/zmatezz/dl2-item-spawner/releases/latest">
      <img src="https://img.shields.io/github/v/release/zmatezz/dl2-item-spawner?style=flat-square&label=download&color=00A8E8" alt="Download" />
    </a>
    <img src="https://img.shields.io/badge/platform-Windows%20x64-2B2D31?style=flat-square" alt="Platform" />
    <img src="https://img.shields.io/badge/license-MIT-23A55A?style=flat-square" alt="License" />
  </p>

  <img src="docs/preview.png" width="900" alt="DL2 Item Spawner Preview" />
</div>

## Features

- Single portable executable for Windows x64, no installation required
- 14,562 embedded internal item IDs with instant search and category filters
- Automatic local `data0.pak` reading for item metadata (durability, price, stack size, rank, rarity)
- Fallback ID-only list mode when `data0.pak` is not found
- Bidirectional sorting (`Default`, `Name`, `Rarity`, `Tier`, `Durability`, `Price`, `Stack`)
- Armor Sets tab with 225 grouped sets for one-click spawning
- Spawn Queue for batch spawning into Inventory or Stash
- Persistent favorites and preferences (`EN`, `PT-BR`, `ES`)
- First-run spotlight tutorial (`?` to replay anytime)
- Optional item icons loaded from a local `icons/` folder

## Disclaimer

Intended for single-player / offline use. Items added in single-player or offline mode remain available when playing online. Original game memory bytes are restored on detach or exit.

## License

[MIT](LICENSE)
