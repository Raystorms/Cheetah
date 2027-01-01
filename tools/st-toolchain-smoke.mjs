import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { copyFileSync, mkdirSync, mkdtempSync, rmSync, statSync, writeFileSync } from "node:fs";
import { join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const bin = process.argv[2];
assert.ok(bin && process.env.PURR_VERSION, "usage: PURR_VERSION=<version> node tools/st-toolchain-smoke.mjs <unpacked bin>");
const suffix = process.platform === "win32" ? ".exe" : "";
const purr = resolve(bin, `purr${suffix}`);
const build = fileURLToPath(new URL("../build/", import.meta.url));
const fixture = fileURLToPath(new URL("../compiler/csharp/tests/identity-asset-family/", import.meta.url));
const work = mkdtempSync(join(build, "st-smoke-"));

function run(program, args) {
    const result = spawnSync(program, args, { cwd: work, encoding: "utf8", timeout: 120000, windowsHide: true });
    const output = result.stdout + result.stderr;
    if (result.stdout) console.log(result.stdout.trimEnd());
    if (result.error) throw result.error;
    assert.equal(result.status, 0, `${program} ${args.join(" ")} failed:\n${result.stderr}`);
    return output;
}

function put(path, content) {
    writeFileSync(join(work, path), content);
}

try {
    const version = run(purr, ["--version"]);
    assert.equal(version.split(/\r?\n/)[0], `purr ${process.env.PURR_VERSION}`);
    if (process.env.PURR_ARCHIVE) assert.match(version, /^clang:\s+built in /m);

    mkdirSync(join(work, "simple"));
    put("simple/main.purr", "singleton Count { int n; }\nsystem Tick(mut Count c) { c.n += 1; }\nscene Main { }\n");
    run(purr, ["build", "simple", "-o", `out/simple${suffix}`]);
    run(join(work, `out/simple${suffix}`), ["--frames", "3"]);
    console.log("Desktop game built and ran for three frames.");

    // Use the lowerer's existing v2 facts and game code, but no pre-baked data rows.
    const assets = "family/Assets";
    const lowered = "family/Library/Purr/csharp";
    mkdirSync(join(work, assets), { recursive: true });
    mkdirSync(join(work, lowered), { recursive: true });
    copyFileSync(join(fixture, "identity-asset-family.identities.expected"), join(work, lowered, "Game.identities.json"));
    copyFileSync(join(fixture, "identity-asset-family.purr.expected"), join(work, lowered, "Game.purr"));
    copyFileSync(join(fixture, "scene.purr"), join(work, assets, "scene.purr"));
    copyFileSync(join(fixture, "objects.tprefab"), join(work, assets, "objects.tprefab"));

    const guard = "7e5700000000000000000000000000c5";
    const spark = "7e5700000000000000000000000000c6";
    put("family/Deck.cs.meta", "fileFormatVersion: 2\nguid: 7e5700000000000000000000000000c3\n");
    put("family/Guard.cs.meta", `fileFormatVersion: 2\nguid: ${guard}\n`);
    put("family/Spark.cs.meta", `fileFormatVersion: 2\nguid: ${spark}\n`);
    put(`${assets}/Deck.asset.meta`, "fileFormatVersion: 2\nguid: 7e5700000000000000000000000000c4\n");
    put(`${assets}/Deck.asset`, `%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_Script: {fileID: 11500000, guid: ${guard}, type: 3}
  m_Name: Twin
  cost: 6
  armor: 8
--- !u!114 &-42
MonoBehaviour:
  m_Script: {fileID: 11500000, guid: ${spark}, type: 3}
  m_Name: Twin
  cost: 5
  bonus: 2
  damage: 11
  next: {fileID: 11400000}
  choices:
  - {fileID: 11400000}
  - {fileID: 0}
`);
    put(`${assets}/report.purr`, `extern void report(int score);
system Report(Deck deck) { if (deck.score != 0) report(deck.score); }
`);
    put(`${assets}/report.c`, `#include <stdio.h>
void report(int score)
{
    fprintf(stderr, "Asset family score: %d\\n", score);
}
`);
    run(purr, ["build", assets, "--assets", assets, "-o", `out/family${suffix}`]);
    const played = run(join(work, `out/family${suffix}`), ["--frames", "60"]);
    const scores = [...played.matchAll(/^Asset family score: (\d+)\r?$/gm)].map(match => Number(match[1]));
    assert.ok(scores.length, "the game never read the baked asset family");
    for (const score of scores) assert.equal(score, 16133, "asset family score from asset_family_test.c");
    console.log(`Asset family game ran and reported score ${scores[0]}.`);

    if (process.env.PURR_ARCHIVE) {
        console.log(`${process.env.PURR_ARCHIVE}: ${statSync(process.env.PURR_ARCHIVE).size} bytes`);
    }
} finally {
    rmSync(work, { recursive: true, force: true, maxRetries: 5, retryDelay: 100 });
}
