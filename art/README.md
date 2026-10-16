# Pressure workshop source artwork

All illustration geometry is original to this project and reproducible in
`tools/build-assets.py`. No game or sibling-mod texture is an input. The source
PNGs and SCML are editable production assets; `native-decoded/` contains
verification previews reconstructed from compiled native bytes.

Palette and scale: `palette.json`. Native package/clip inventory: generated
`asset-manifest.json`. Integration and verification details: `docs/art-assets.md`.

Run `tools/build-assets.ps1` with an existing Python/Pillow and Kanimal compiler.
These development tools and source illustrations are not runtime dependencies.
