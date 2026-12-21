const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const os = require('node:os');
const { spawnSync } = require('node:child_process');

const workflow = fs.readFileSync(path.join(__dirname, '../../.github/workflows/release.yml'), 'utf8');
const scripts = [...workflow.matchAll(/^          script: \|\r?\n((?:^            .*\r?\n|^\s*\r?\n)*)/gm)]
  .map(match => match[1].replace(/^            /gm, ''));
const AsyncFunction = Object.getPrototypeOf(async function () {}).constructor;
const context = { repo: { owner: 'example', repo: 'clickit' } };
const sha = 'a'.repeat(40);

assert.match(workflow, /CLICKIT_RELEASE_TAG:\s*\$\{\{\s*steps\.draft\.outputs\.tag\s*\}\}/,
  'release builds must receive the resolved draft tag');
assert.match(workflow, /\.Parameters\.ContainsKey\('ClickItReleaseTag'\)/,
  'older draft targets without the tag parameter must remain buildable');
assert.match(workflow, /\$tagArguments\.ClickItReleaseTag\s*=\s*\$env:CLICKIT_RELEASE_TAG/,
  'supported builds must receive the resolved release tag');
assert.equal((workflow.match(/invoke-build-and-test\.ps1[^\r\n]*@tagArguments/g) || []).length, 2,
  'both host builds must receive the selected tag arguments');

function testBuildArguments() {
  const block = workflow.match(/- name: Build and test PoE1 and PoE2[\s\S]*?run: \|\r?\n((?:^          .+\r?\n)+)/m)?.[1];
  assert.ok(block, 'release build commands must be present');
  const commands = block.replace(/^          /gm, '');
  const temp = fs.mkdtempSync(path.join(os.tmpdir(), 'clickit-release-args-'));
  try {
    const scriptsDir = path.join(temp, 'Tests', 'Scripts');
    fs.mkdirSync(scriptsDir, { recursive: true });
    const fake = path.join(scriptsDir, 'invoke-build-and-test.ps1');
    for (const supportsTag of [true, false]) {
      fs.writeFileSync(fake, `param([string]$Configuration,[string]$BuildTool,[switch]$NoIncrementalBuild,[string]$ClickItHost${supportsTag ? ',[string]$ClickItReleaseTag' : ''})\n` +
        `Write-Output "host=$ClickItHost tag=${supportsTag ? '$ClickItReleaseTag' : 'legacy'}"\nexit 0\n`);
      const result = spawnSync('powershell', ['-NoProfile', '-NonInteractive', '-Command', commands], {
        cwd: temp, encoding: 'utf8', env: { ...process.env, CLICKIT_RELEASE_TAG: 'v4.0.0' }
      });
      assert.equal(result.status, 0, result.stderr);
      const expectedTag = supportsTag ? 'v4.0.0' : 'legacy';
      assert.match(result.stdout, new RegExp(`host= tag=${expectedTag}`));
      assert.match(result.stdout, new RegExp(`host=PoE2 tag=${expectedTag}`));
    }
  } finally {
    fs.rmSync(temp, { recursive: true, force: true });
  }
}

testBuildArguments();

assert.ok(workflow.indexOf('Find draft release and resolve target') < workflow.indexOf('Checkout draft target'));
assert.match(workflow, /ref: \$\{\{ steps\.draft\.outputs\.sha \}\}/);
assert.match(workflow, /- name: Checkout draft target[\s\S]*?persist-credentials: false/);
assert.doesNotMatch(workflow, /inputs\.(?:version|target|title|notes|release_type)/);
assert.equal((workflow.match(/^          debug: false$/gm) || []).length, 2,
  'both GitHub API actions must disable request debug logging');

async function testDiscovery() {
  assert.ok(scripts[0], 'draft discovery must be an executable github-script step');
  const discover = new AsyncFunction('github', 'context', 'core', scripts[0]);
  const draft = { draft: true, id: 42, tag_name: 'v1.2.3', target_commitish: 'release-branch' };
  let releases = [];
  let refs = [];
  let tagError;
  let annotated = false;
  const outputs = {};
  const github = {
    paginate: async () => releases,
    rest: {
      git: {
        getRef: async () => { if (tagError) throw tagError; return { data: { object: { type: annotated ? 'tag' : 'commit', sha } } }; },
        getTag: async () => ({ data: { object: { type: 'commit', sha } } })
      },
      repos: {
        listReleases: () => {},
        getCommit: async ({ ref }) => { refs.push(ref); return { data: { sha } }; }
      }
    }
  };
  const core = { setOutput: (key, value) => { outputs[key] = value; } };
  await assert.rejects(discover(github, context, core), /Create a draft release/);
  releases = [draft, { ...draft, id: 43 }];
  await assert.rejects(discover(github, context, core), /More than one draft/);
  releases = [draft];
  await discover(github, context, core);
  assert.equal(refs.pop(), sha);
  assert.equal(outputs.sha, sha);
  assert.equal(outputs.id, '42');
  annotated = true;
  await discover(github, context, core);
  assert.equal(refs.pop(), sha, 'annotated tags must resolve to their commit');
  annotated = false;
  tagError = { status: 404 };
  await discover(github, context, core);
  assert.equal(refs.pop(), 'release-branch');
  tagError = Object.assign(new Error('fake-token-must-not-appear'), { status: 403 });
  await assert.rejects(discover(github, context, core), error =>
    error.status === 403 && !error.message.includes('fake-token-must-not-appear'));
}

function testReferenceKeyErrors() {
  const temp = fs.mkdtempSync(path.join(os.tmpdir(), 'clickit-secret-test-'));
  const bundle = path.join(temp, 'fixture.enc');
  const output = path.join(temp, 'output');
  const script = path.join(__dirname, 'unlock-host-references.ps1');
  try {
    fs.writeFileSync(bundle, Buffer.alloc(64, 19));
    for (const key of ['fake-invalid-key-DO-NOT-LOG!', Buffer.alloc(32, 21).toString('base64'), Buffer.alloc(64, 22).toString('base64')]) {
      const result = spawnSync('powershell', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', script,
        '-BundlePath', bundle, '-OutputPath', path.join(temp, 'output')],
        { encoding: 'utf8', env: { ...process.env, CLICKIT_POE2_REFERENCE_KEY: key } });
      assert.equal(result.status, 1, 'invalid fixture key must be rejected');
      assert.ok(!(result.stdout + result.stderr).includes(key), 'key must never appear in command output');
    }

    const crypto = require('crypto');
    const keyBytes = Buffer.alloc(64, 23);
    const iv = Buffer.alloc(16, 24);
    const archive = Buffer.from('UEsDBBQAAAAAAIpxjl3lRcAuGgAAABoAAAALAAAARml4dHVyZS5kbGxQUklWQVRFLUZJWFRVUkUtRE8tTk9ULUxPR1BLAQIUABQAAAAAAIpxjl3lRcAuGgAAABoAAAALAAAAAAAAAAAAAACAAQAAAABGaXh0dXJlLmRsbFBLBQYAAAAAAQABADkAAABDAAAAAAA=', 'base64');
    const cipher = crypto.createCipheriv('aes-256-cbc', keyBytes.subarray(0, 32), iv);
    const ciphertext = Buffer.concat([cipher.update(archive), cipher.final()]);
    const tag = crypto.createHmac('sha256', keyBytes.subarray(32)).update(Buffer.concat([iv, ciphertext])).digest();
    fs.writeFileSync(bundle, Buffer.concat([iv, tag, ciphertext]));
    const key = keyBytes.toString('base64');
    const result = spawnSync('powershell', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', script,
      '-BundlePath', bundle, '-OutputPath', output],
      { encoding: 'utf8', env: { ...process.env, CLICKIT_POE2_REFERENCE_KEY: key } });
    assert.equal(result.status, 0, 'valid synthetic bundle must decrypt');
    assert.ok(!(result.stdout + result.stderr).includes(key), 'key must not appear on success');
    assert.ok(!(result.stdout + result.stderr).includes('PRIVATE-FIXTURE-DO-NOT-LOG'), 'decrypted content must not appear in logs');
    assert.equal(fs.readFileSync(path.join(output, 'Fixture.dll'), 'utf8'), 'PRIVATE-FIXTURE-DO-NOT-LOG');
  } finally {
    const extracted = path.join(output, 'Fixture.dll');
    if (fs.existsSync(extracted)) fs.unlinkSync(extracted);
    if (fs.existsSync(output)) fs.rmdirSync(output);
    fs.unlinkSync(bundle);
    fs.rmdirSync(temp);
  }
}

async function testPublication() {
  assert.ok(scripts[1], 'draft publication must be an executable github-script step');
  const publish = new AsyncFunction('github', 'context', 'core', 'require', scripts[1]);
  const saved = { ...process.env };
  Object.assign(process.env, { RELEASE_ID: '42', RELEASE_TAG: 'v1.2.3', RELEASE_TARGET: 'release-branch', RELEASE_SHA: sha });
  const notes = 'Manual notes: café, ™, 日本語, emoji 🚀\r\nSecond line.';
  const link = '**Full Changelog**: https://github.com/example/clickit/compare/v1.2.2...v1.2.3';
  let draft = { draft: true, tag_name: 'v1.2.3', target_commitish: 'release-branch', body: notes, prerelease: true, name: 'Custom title' };
  let tagExists = false;
  let commitSha = sha;
  let assets = [];
  let uploads = [];
  let updates = [];
  let releaseFailure;
  const crypto = require('node:crypto');
  let extraAssetOnUpload = false;
  const github = {
    paginate: async () => assets,
    rest: {
      git: { getRef: async () => { if (!tagExists) throw { status: 404 }; return { data: { object: { type: 'commit', sha: commitSha } } }; } },
      repos: {
        getRelease: async () => { if (releaseFailure) throw releaseFailure; return { data: draft }; },
        getCommit: async () => ({ data: { sha: commitSha } }),
        generateReleaseNotes: async () => ({ data: { body: `## What's Changed\n\n${link}` } }),
        listReleaseAssets: () => {},
        uploadReleaseAsset: async args => {
          uploads.push(args);
          assets.push({ name: args.name, digest: 'sha256:' + crypto.createHash('sha256').update(args.data).digest('hex') });
          if (extraAssetOnUpload) assets.push({ name: 'fake-sensitive-name.txt' });
        },
        updateRelease: async args => updates.push(args)
      }
    }
  };
  const fakeRequire = name => name === 'fs'
    ? { readFileSync: file => Buffer.from(file) }
    : require(name);
  const run = () => publish(github, context, {}, fakeRequire);
  try {
    await run();
    assert.equal(uploads.length, 2);
    assert.equal(updates.length, 1);
    assert.equal(updates[0].body, `${notes}\n\n${link}`);
    assert.equal(updates[0].draft, false);
    assert.equal(updates[0].target_commitish, sha);
    assert.ok(!Object.hasOwn(updates[0], 'name') && !Object.hasOwn(updates[0], 'prerelease'));

    uploads = []; updates = []; tagExists = true;
    draft = { ...draft, body: `${notes}\n\n${link}` };
    assets = ['ClickIt-PoE1.dll', 'ClickIt-PoE2.dll'].map(name => ({
      name, digest: 'sha256:' + crypto.createHash('sha256').update(`artifacts/Plugins/Compiled/ClickIt/${name}`).digest('hex')
    }));
    await run();
    assert.equal(uploads.length, 0, 'retry must not upload duplicate assets');
    assert.equal(updates[0].body, draft.body, 'retry must not duplicate the changelog');
    assert.ok(!Object.hasOwn(updates[0], 'target_commitish'), 'existing tags determine the commit');

    updates = []; assets[0].digest = 'sha256:wrong';
    await assert.rejects(run(), /different or unverifiable/);
    assert.equal(updates.length, 0);
    assets = [{ name: 'fake-sensitive-name.txt' }];
    await assert.rejects(run(), error => /unexpected attachment/.test(error.message) &&
      !error.message.includes('fake-sensitive-name'));
    assert.equal(uploads.length, 0);
    assets = []; extraAssetOnUpload = true;
    await assert.rejects(run(), /unexpected attachment/);
    assert.equal(updates.length, 0);
    extraAssetOnUpload = false;
    assets = []; commitSha = 'b'.repeat(40);
    await assert.rejects(run(), /moved after the build/);
    assert.equal(updates.length, 0);
    commitSha = sha; draft = { ...draft, draft: false };
    await assert.rejects(run(), /no longer the original draft/);
    releaseFailure = Object.assign(new Error('fake-release-token-must-not-appear'), { status: 403 });
    await assert.rejects(run(), error => error.status === 403 && !error.message.includes('fake-release-token-must-not-appear'));
  } finally {
    for (const key of ['RELEASE_ID', 'RELEASE_TAG', 'RELEASE_TARGET', 'RELEASE_SHA']) {
      if (saved[key] === undefined) delete process.env[key]; else process.env[key] = saved[key];
    }
  }
}

testDiscovery().then(testPublication).then(testReferenceKeyErrors).then(() => console.log('Draft release workflow checks passed.'))
  .catch(error => { console.error(error); process.exitCode = 1; });
