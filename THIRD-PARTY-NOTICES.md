# Third-party notices

SafeOpen is free and open source under the [MIT License](LICENSE) (Copyright (c) 2026 Zach Higley).

Conversion depends on the following open-source components. Full Magick.NET / ImageMagick delegate notices are redistributed from the Magick.NET-Q8-x64 package `Notice.txt`.

## Magick.NET / ImageMagick

- **Magick.NET** — Apache License 2.0 (Dirk Lemstra)
- **ImageMagick** — ImageMagick License (https://imagemagick.org/license/)
- Native delegates shipped with Magick.NET-Q8-x64 15.1.2 include **libheif** under **LGPL-3.0** (not GPL/AGPL for the library itself). Other delegates use permissive licenses (BSD, MIT, Apache-2.0, zlib, etc.) as listed in Magick.NET `Notice.txt`.
- Shipping builds include **win-x64 natives only** (no linux/osx/arm64 Magick or PDFium binaries in the published exe/MSIX).

### libheif (excerpt)

```
[libheif 1.23.7 (2026-10-26) (https://github.com/ImageMagick/heif/tree/498042a72e805c50e5e84b57e15327f3cfdf6a63)]

* The library `libheif` is distributed under the terms of the GNU Lesser General Public License.
* The sample applications and the Go and C++ wrappers are distributed under the terms of the MIT License.

License texts below and in the `COPYING` files of the corresponding subfolders.

----------------------------------------------------------------------

                   GNU LESSER GENERAL PUBLIC LICENSE
                       Version 3, 29 June 2007

 Copyright (C) 2007 Free Software Foundation, Inc. <http://fsf.org/>
 Everyone is permitted to copy and distribute verbatim copies
 of this license document, but changing it is not allowed.


  This version of the GNU Lesser General Public License incorporates
the terms and conditions of version 3 of the GNU General Public
License, supplemented by the additional permissions listed below.

  0. Additional Definitions.

  As used herein, "this License" refers to version 3 of the GNU Lesser
General Public License, and the "GNU GPL" refers to version 3 of the GNU
General Public License.

  "The Library" refers to a covered 
…(full LGPL-3.0 text in Magick.NET Notice.txt)…
```

The complete Magick.NET `Notice.txt` for the pinned package version is vendored at
[docs/Magick.NET-Notice.txt](docs/Magick.NET-Notice.txt) and published on NuGet as Magick.NET-Q8-x64 15.1.2.

## PDFtoImage

- **PDFtoImage** 4.1.1 — MIT License (David Sungaila)
- Uses **PDFium** (BSD-style / Apache-2.0 components via Chromium PDFium) and **SkiaSharp** (BSD-3-Clause)
- Published packages ship only the **win-x64** `pdfium.dll` (Linux/macOS/WASM/arm64/x86 PDFium assets are stripped at publish).

Verified: https://github.com/sungaila/PDFtoImage/blob/master/LICENSE (MIT)

## Explicitly not used

- **PDFsharp 6.x** — dual AGPL / commercial (not MIT). Images→PDF uses Magick.NET instead.
- **iText / Ghostscript** — AGPL/GPL; not used.

## SafeOpen mesh converters

STL / OBJ / 3MF readers and writers in `SafeOpen.Core` are original code under the repository LICENSE.
