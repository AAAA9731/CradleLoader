# AicTmapToCmap

Converts AliceInCradle vanilla TMAP v4 into `.cmap` files editable with CradleLoader.Map; supports single files, folder batches and recursive conversion.

```powershell
# Run from the CradleLoader repository root; <game folder> is the one that contains AliceInCradle_Data
dotnet run --project tools\AicTmapToCmap -- `
  "<game folder>\AliceInCradle_Data\StreamingAssets\m2d\forest_01.tmap" `
  -o "out\forest_01.cmap"
```

To compile the result and enter it in game for testing, add `--key cl_test_forest_01` to avoid conflicting with the vanilla key;
for visual comparison between the editor and vanilla only, the default key can be kept.

Batch conversion:

```powershell
dotnet run --project tools\AicTmapToCmap -- `
  "<game folder>\AliceInCradle_Data\StreamingAssets\m2d" `
  -o "out\cmap" --recursive
```

By default the program looks upward from the current folder (or the program's folder) for the CradleLoader repository, locates the game with `aic_path.txt` in its root (the same file `deploy.ps1` uses), and reads
`AliceInCradle_Data/StreamingAssets/m2d/__m2d_chips.dat` to restore the imageId,
PixelLiner source path and image geometry in the TMAP. `--game-root` or `--chips` can also be given explicitly.

- Input TMAP files are always read-only; existing output is not overwritten by default, which requires adding `--force` explicitly.
- Folder batch mode ignores `*.old.tmap` backups; when such a file is passed explicitly, it is still parsed and structural errors in it are reported.
- The generated CMAP contains no vanilla PNG/PXLS pixel data, only resource path references and map structure.
- CP/PIC, PAT_CHANGE, LP, GRD (including SLICER), SM, JOINT, CSP, editor extra fields and mesh rectangles are all converted.
- Every output goes through the official CradleLoader.Map CMAP validator; no file is written when there are structural errors.
