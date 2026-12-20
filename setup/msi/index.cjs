// Local adaptation of AliceOh/CreateWindowsInstaller, index.js (MIT, see AliceOh-LICENSE.txt).
// https://github.com/AliceOh/CreateWindowsInstaller/blob/4b2465d50f69dc6376ac9c9081750957b1ecbbec/index.js
// Use portable tools instead of a provisioned Actions runner. Keep build, bin and
// set-guid confined to a fresh staging directory. Never feed the whole dist folder to the action.
const {execFileSync} = require('node:child_process');
const fs = require('node:fs');
const path = require('node:path');

function setPath(wix) {
  const wixPath = path.join(wix, 'bin');
  process.env.Path = wixPath + path.delimiter + process.env.Path;
}

function go_msi(version, exefile, tool) {
  const cwd = process.cwd();
  const buildPath = path.join(cwd, 'build');
  const binPath = path.join(cwd, 'bin');
  const appPath = path.join(cwd, 'application');
  if (fs.readdirSync(appPath).join() !== exefile) throw new Error('Expected only the wizard in application/');
  fs.mkdirSync(buildPath);
  fs.mkdirSync(binPath);
  fs.cpSync(appPath, binPath, {recursive: true});

  const options = {stdio: 'inherit', windowsHide: true};
  execFileSync(tool, ['set-guid'], options);
  execFileSync(tool, [
    'make', '--msi', 'Kerosene-Setup.msi', '--out', buildPath,
    '--version', version, '--arch', 'amd64', '--src', path.join(cwd, 'templates'), '--keep'
  ], options);
}

const [, , tools, version] = process.argv;
if (!path.isAbsolute(tools) || !/^\d+\.\d+\.\d+$/.test(version)) throw new Error('Run setup/Build-Msi.ps1');
setPath(path.join(tools, 'wix'));
go_msi(version, 'Kerosene-Setup.exe', path.join(tools, 'go', 'go-msi.exe'));
