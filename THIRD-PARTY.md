# Credits and third-party notices

Kerosene Setup Community Edition is maintained independently by [mokkamokacaffe](https://github.com/mokkamokacaffe). Kerosene and its artwork are by [ACDevkit and the Kerosene contributors](https://github.com/ACDevkit/Kerosene). The banner and app icon come from that project. See the [MIT license](LICENSE).

## Included in the Windows package

- The wizard embeds the [Kerosene v0.14.0-alpha release](https://github.com/ACDevkit/Kerosene/releases/tag/v0.14.0-alpha) archives for LARP and VIctory/Darner. They include [ViceHook](https://github.com/0x000NULL/vicehook) by Ethan Aldrich ([MIT license](sdk/vicehook/LICENSE)). The LARP package also includes [SDL 3](https://github.com/libsdl-org/SDL) under the zlib license. The original notices travel with the archives. See the [full Kerosene third-party credits](release/THIRD-PARTY.txt), including the attribution to KLVS and Z-ROX for Body Shape research.
- [BouncyCastle.Cryptography 2.7.0](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) verifies the signature on the Workshop index. The build embeds the package license in the desktop wizard.
- The MSI uses the Deployment Tools Foundation Windows Installer assembly and native host from [WiX Toolset 3.14.1](https://github.com/wixtoolset/wix3/releases/tag/wix3141rtm). [Corresponding source](https://github.com/wixtoolset/wix3/tree/wix3141rtm) and the Microsoft Reciprocal License below cover the WiX components.

## Workshop

The preview and test fixtures use public catalogue information from the [Kerosene Workshop](https://kerosene.gg/workshop/). The preview illustrates a snapshot. The desktop wizard can retrieve the live catalogue. Workshop addons and themes remain the work of their listed authors and have their own terms. They are separate downloads.

## Build and test tools

The [MSI adapter](setup/msi/index.cjs) adapts Alice's [CreateWindowsInstaller](https://github.com/AliceOh/CreateWindowsInstaller/blob/4b2465d50f69dc6376ac9c9081750957b1ecbbec/index.js) under its [MIT license](setup/msi/AliceOh-LICENSE.txt). The build uses [go-msi 1.0.2](https://github.com/mh-cbon/go-msi/releases/tag/1.0.2), WiX and [7-Zip](https://www.7-zip.org/). [sharp](https://github.com/lovell/sharp) and [Playwright](https://github.com/microsoft/playwright) prepare artwork and exercise the browser demo.

## Bouncy Castle notice

MIT License (https://opensource.org/licenses/MIT)

Copyright (c) 2000-2026 The Legion of the Bouncy Castle Inc. (https://www.bouncycastle.org).
Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
associated documentation files (the "Software"), to deal in the Software without restriction,
including without limitation the rights to use, copy, modify, merge, publish, distribute,
sub license, and/or sell copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions: The above copyright notice and this
permission notice shall be included in all copies or substantial portions of the Software.

**THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT
NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT
OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.**

## WiX notice

```text
Copyright (c) .NET Foundation and contributors.
This software is released under the Microsoft Reciprocal License (MS-RL) (the "License"); you may not use the software except in compliance with the License.

The text of the Microsoft Reciprocal License (MS-RL) can be found online at:
 http://opensource.org/licenses/ms-rl


Microsoft Reciprocal License (MS-RL)

This license governs use of the accompanying software. If you use the software, you accept this license. If you do not accept the license, do not use the software.

1. Definitions
 The terms "reproduce," "reproduction," "derivative works," and "distribution" have the same meaning here as under U.S. copyright law.
 A "contribution" is the original software, or any additions or changes to the software.
 A "contributor" is any person that distributes its contribution under this license.
 "Licensed patents" are a contributor's patent claims that read directly on its contribution.

2. Grant of Rights
 (A) Copyright Grant- Subject to the terms of this license, including the license conditions and limitations in section 3, each contributor grants you a non-exclusive, worldwide, royalty-free copyright license to reproduce its contribution, prepare derivative works of its contribution, and distribute its contribution or any derivative works that you create.
 (B) Patent Grant- Subject to the terms of this license, including the license conditions and limitations in section 3, each contributor grants you a non-exclusive, worldwide, royalty-free license under its licensed patents to make, have made, use, sell, offer for sale, import, and/or otherwise dispose of its contribution in the software or derivative works of the contribution in the software.

3. Conditions and Limitations
 (A) Reciprocal Grants- For any file you distribute that contains code from the software (in source code or binary format), you must provide recipients the source code to that file along with a copy of this license, which license will govern that file. You may license other files that are entirely your own work and do not contain code from the software under any terms you choose.
 (B) No Trademark License- This license does not grant you rights to use any contributors' name, logo, or trademarks.
 (C) If you bring a patent claim against any contributor over patents that you claim are infringed by the software, your patent license from such contributor to the software ends automatically.
 (D) If you distribute any portion of the software, you must retain all copyright, patent, trademark, and attribution notices that are present in the software.
 (E) If you distribute any portion of the software in source code form, you may do so only under this license by including a complete copy of this license with your distribution. If you distribute any portion of the software in compiled or object code form, you may only do so under a license that complies with this license.
 (F) The software is licensed "as-is." You bear the risk of using it. The contributors give no express warranties, guarantees or conditions. You may have additional consumer rights under your local laws which this license cannot change. To the extent permitted under your local laws, the contributors exclude the implied warranties of merchantability, fitness for a particular purpose and non-infringement.
```
