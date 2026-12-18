import { readFileSync } from "node:fs";
import assert from "node:assert/strict";

const global = JSON.parse(readFileSync("global.json", "utf8"));
const devcontainer = JSON.parse(
  readFileSync(".devcontainer/devcontainer.json", "utf8"),
);
const containerVersion =
  devcontainer.features["ghcr.io/devcontainers/features/dotnet:2"].version;

assert.equal(
  containerVersion,
  global.sdk.version,
  "Keep the devcontainer .NET SDK version aligned with global.json",
);
assert.equal(
  global.sdk.rollForward,
  "latestPatch",
  "Keep global.json SDK rollForward set to latestPatch",
);
console.log(`.NET SDK declarations agree: ${global.sdk.version} (latestPatch)`);
