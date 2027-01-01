const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');

const contents = require('./contents.js');

function licenseMeta(guid) {
    return `fileFormatVersion: 2
guid: ${guid}
TextScriptImporter:
  externalObjects: {}
  userData:
  assetBundleName:
  assetBundleVariant:
`;
}

function stageProduct(root, unitextDir) {
    const work = fs.mkdtempSync(path.join(root, '.assetstore-'));
    const stage = path.join(work, 'package');
    const source = path.join(work, 'source');
    execFileSync(process.execPath, [path.join(unitextDir, 'tools~', 'samples-pack.js'), unitextDir, stage], { stdio: 'inherit' });
    fs.renameSync(unitextDir, source);
    fs.renameSync(stage, unitextDir);
    const git = path.join(source, '.git');
    if (fs.existsSync(git)) fs.renameSync(git, path.join(unitextDir, '.git'));
    fs.rmSync(work, { recursive: true });
}

function dropUnitextLicense(unitextDir) {
    fs.rmSync(path.join(unitextDir, 'LICENSE.md'), { force: true });
    fs.rmSync(path.join(unitextDir, 'LICENSE.md.meta'), { force: true });

    const manifestPath = path.join(unitextDir, 'package.json');
    const manifest = JSON.parse(fs.readFileSync(manifestPath, 'utf8'));
    delete manifest.license;
    fs.writeFileSync(manifestPath, JSON.stringify(manifest, null, 4) + '\n');

    const readmePath = path.join(unitextDir, 'README.md');
    const readme = fs.readFileSync(readmePath, 'utf8');
    fs.writeFileSync(readmePath, readme.replace(/## [^\r\n]* License\r?\n[\s\S]*?(?=## [^\r\n]* Third-Party)/, ''));
}

function renameLicense(packageDir, license) {
    const source = path.join(packageDir, 'LICENSE.md');
    const target = path.join(packageDir, license.name);

    if (fs.existsSync(source)) fs.renameSync(source, target);
    fs.rmSync(source + '.meta', { force: true });

    if (fs.existsSync(target)) fs.writeFileSync(target + '.meta', licenseMeta(license.guid));
}

function verify(root) {
    const problems = [];
    const unitextDir = contents.dir(root, contents.PRODUCT);

    if (!fs.existsSync(path.join(unitextDir, 'Samples~'))) problems.push(`${unitextDir}/Samples~ is missing`);
    if (fs.existsSync(path.join(unitextDir, 'Samples'))) problems.push(`${unitextDir}/Samples is still visible`);
    if (fs.existsSync(path.join(unitextDir, 'LICENSE.md'))) problems.push(`${unitextDir}/LICENSE.md was not removed`);
    if (JSON.parse(fs.readFileSync(path.join(unitextDir, 'package.json'), 'utf8')).license !== undefined) {
        problems.push(`${unitextDir}/package.json still declares a license`);
    }

    for (const r of contents.ROOTS) {
        const packageDir = contents.dir(root, r.package);
        if (!fs.existsSync(path.join(packageDir, 'package.json'))) { problems.push(`${packageDir} is not a package`); continue; }
        for (const p of r.include) if (!fs.existsSync(path.join(packageDir, p))) problems.push(`${packageDir}/${p} is missing`);
        if (!r.license) continue;
        const license = path.join(packageDir, r.license.name);
        if (fs.existsSync(path.join(packageDir, 'LICENSE.md'))) problems.push(`${packageDir}/LICENSE.md was not renamed`);
        if (!fs.existsSync(license)) problems.push(`${license} is missing`);
        else if (!fs.existsSync(license + '.meta')) problems.push(`${license}.meta is missing`);
    }

    if (problems.length > 0) {
        throw new Error(`Asset Store transform did not reach the expected state:\n  ${problems.join('\n  ')}`);
    }
}

function apply(root) {
    const unitextDir = contents.dir(root, contents.PRODUCT);
    if (!fs.existsSync(path.join(unitextDir, 'package.json'))) throw new Error(`Not a package directory: ${unitextDir}`);

    stageProduct(root, unitextDir);
    dropUnitextLicense(unitextDir);
    for (const r of contents.ROOTS) if (r.license) renameLicense(contents.dir(root, r.package), r.license);
    verify(root);
}

module.exports = { apply };

if (require.main === module) {
    const [root] = process.argv.slice(2);

    if (!root) {
        console.error('Usage: node transform.js <projectRoot>');
        process.exit(1);
    }

    try {
        apply(path.resolve(root));
        console.log('Asset Store transform applied.');
    } catch (e) {
        console.error(e.message);
        process.exit(1);
    }
}
