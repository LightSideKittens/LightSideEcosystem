const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const transform = require('./assetstore/transform.js');
const contents = require('./assetstore/contents.js');

const mode = process.argv[2];

if (mode !== 'prepare' && mode !== 'restore') {
    console.error('Usage: node Tools/assetstore.js prepare|restore');
    process.exit(1);
}

const root = path.join(__dirname, '..');
const unitext = contents.dir(root, contents.PRODUCT);
const myspace = path.join(root, 'Assets', 'UniText_MySpace');
const stash = path.join(root, 'Library', 'LightSide', 'AssetStoreStash');
const packed = ['WebGLDemo', 'Slideshow'];
const licensed = contents.ROOTS.filter(r => r.license);

function hasFiles(dir) {
    return fs.readdirSync(dir, { withFileTypes: true })
        .some(e => e.isDirectory() ? hasFiles(path.join(dir, e.name)) : true);
}

function moveDir(from, to) {
    if (!fs.existsSync(from)) return;
    if (fs.existsSync(to)) {
        if (hasFiles(to)) {
            console.error(`Cannot move ${from} onto ${to}: destination already holds files`);
            process.exit(1);
        }
        fs.rmSync(to, { recursive: true });
    }
    fs.renameSync(from, to);
}

function moveFile(from, to) {
    if (fs.existsSync(from)) fs.renameSync(from, to);
}

function run(command, args, cwd) {
    execFileSync(command, args, { cwd, stdio: 'inherit' });
}

if (mode === 'prepare') {
    fs.mkdirSync(stash, { recursive: true });
    for (const name of packed) {
        moveDir(path.join(myspace, name), path.join(stash, name));
        moveFile(path.join(myspace, name + '.meta'), path.join(stash, name + '.meta'));
    }

    for (const r of licensed) {
        fs.mkdirSync(path.join(stash, r.package), { recursive: true });
        fs.copyFileSync(path.join(contents.dir(root, r.package), 'LICENSE.md.meta'), path.join(stash, r.package, 'LICENSE.md.meta'));
    }

    transform.apply(root);

    console.log('Done. Upload to Asset Store, then run: Tools\\assetstore-restore.bat');
} else {
    run('node', [path.join(unitext, 'tools~', 'samples-pack.js'), 'show', unitext]);

    for (const name of packed) {
        moveDir(path.join(stash, name), path.join(myspace, name));
        moveFile(path.join(stash, name + '.meta'), path.join(myspace, name + '.meta'));
    }

    for (const r of licensed) {
        const dir = contents.dir(root, r.package);
        moveFile(path.join(dir, r.license.name), path.join(dir, 'LICENSE.md'));
        fs.rmSync(path.join(dir, r.license.name + '.meta'), { force: true });
        moveFile(path.join(stash, r.package, 'LICENSE.md.meta'), path.join(dir, 'LICENSE.md.meta'));
    }

    run('git', ['checkout', '--', 'LICENSE.md', 'LICENSE.md.meta', 'package.json', 'README.md'], unitext);
    for (const r of contents.ROOTS) run('git', ['status', '--short', '--', '.'], contents.dir(root, r.package));

    console.log('Restored. Every package must be clean above.');
}
