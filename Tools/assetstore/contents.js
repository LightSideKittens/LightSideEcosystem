const fs = require('fs');
const path = require('path');

const PRODUCT = 'media.lightside.unitext';

const ROOTS = [
    {
        package: 'media.lightside.unitext',
        include: ['native~', 'Plugins/Windows~', 'Plugins/macOS~', 'Plugins/Android~', 'Documentation~', 'Agents~'],
        exclude: ['Documentation~/QuadGeometry.md', 'Documentation~/MathSlideBrowserReference.html'],
    },
    {
        package: 'media.lightside.core',
        include: ['Docs~', 'Agents~'],
        exclude: ['Docs~/Notes'],
        license: { name: 'LICENSE-LightSide.Core.md', guid: '470400b9844b872479ddbd2295b41add' },
    },
    {
        package: 'media.lightside.rendering',
        include: ['Native~', 'Docs~', 'Agents~'],
        exclude: ['Native~/gpu/docs', 'Docs~/Notes'],
        license: { name: 'LICENSE-LightSide.Rendering.md', guid: '9c1e2f6a4b7d48e3a05f3d8b6e21c7a4' },
    },
    {
        package: 'media.lightside.ui',
        include: ['Docs~', 'Agents~'],
        exclude: [],
        license: { name: 'LICENSE-LightSide.UI.md', guid: '3f8b5d2e7a1c4964b2d0e6f9a8c35b17' },
    },
];

function dir(root, pkg) {
    return path.join(root, 'Packages', pkg);
}

function manifest(root, pkg) {
    return JSON.parse(fs.readFileSync(path.join(dir(root, pkg), 'package.json'), 'utf8'));
}

function packArgs(root) {
    const args = [];
    for (const r of ROOTS) {
        const base = `Packages/${r.package}`;
        args.push('--include', base);
        for (const p of r.include) args.push('--include', `${base}/${p}`);
        for (const p of r.exclude) args.push('--exclude', `${base}/${p}`);
    }
    return args;
}

function pins(root) {
    const listed = new Set(ROOTS.map(r => r.package));
    const declared = new Map();
    const order = [];
    const visit = pkg => {
        for (const [name, version] of Object.entries(manifest(root, pkg).dependencies || {})) {
            if (!listed.has(name)) continue;
            if (declared.has(name) && declared.get(name) !== version) {
                throw new Error(`${name} is declared both as ${declared.get(name)} and ${version}`);
            }
            if (declared.has(name)) continue;
            declared.set(name, version);
            order.push(name);
        }
    };
    visit(PRODUCT);
    for (let i = 0; i < order.length; i++) visit(order[i]);
    const missing = ROOTS.filter(r => r.package !== PRODUCT && !declared.has(r.package)).map(r => r.package);
    if (missing.length > 0) throw new Error(`${PRODUCT} does not depend on ${missing.join(', ')}`);
    return order.map(name => [name, declared.get(name)]);
}

module.exports = { PRODUCT, ROOTS, dir, packArgs, pins };

if (require.main === module) {
    const root = path.join(__dirname, '..', '..');
    const mode = process.argv[2];
    if (mode === 'args') {
        const args = packArgs(root);
        const spaced = args.filter(a => /\s/.test(a));
        if (spaced.length > 0) throw new Error(`Paths with whitespace cannot be passed as words: ${spaced.join(', ')}`);
        console.log(args.join(' '));
    } else if (mode === 'pins') for (const [name, version] of pins(root)) console.log(`${name} ${version}`);
    else {
        console.error('Usage: node contents.js args|pins');
        process.exit(1);
    }
}
