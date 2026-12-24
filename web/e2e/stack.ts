import { execFileSync } from "node:child_process";
import { createHmac } from "node:crypto";
import { fileURLToPath } from "node:url";

/**
 * The production stack the end-to-end tests run against (task 11.3): the same images, Caddyfile,
 * migration bundle and compose file a release uses, on https://localhost, under a project of its
 * own ("gym-e2e") with its own empty database. It never touches the development database or a
 * local "gym-prod" smoke test, and `down -v` throws it all away afterwards.
 */

const repoRoot = fileURLToPath(new URL("../..", import.meta.url));

export const baseURL = "https://localhost";

/**
 * The members' and trainers' app (roadmap 15.3b). Chrome sends every *.localhost to this machine
 * by itself; Node may not, so the tests reach these two hosts through the browser.
 */
export const siteURL = "https://app.localhost";

/** The gym's public page, for its /qr address. */
export const publicURL = "https://site.localhost";

/**
 * Settings for the throwaway stack. Not secrets: they guard a database that lives for one test
 * run on this machine, like the signing key in the integration tests' GymApiFactory.
 */
export const owner = { userName: "e2eowner", password: "e2e first owner password 1405" };

/** Known to the tests too: they compute a sign-in code from its seed, as the API does. */
export const siteCodeSecret = "end-to-end-tests-site-code-secret-0123456789";

const environment: NodeJS.ProcessEnv = {
  ...process.env,
  // The repository's own .env configures the development database; none of it applies here.
  COMPOSE_DISABLE_ENV_FILE: "true",
  DOMAIN: "localhost",
  SITE_DOMAIN: "app.localhost",
  PUBLIC_DOMAIN: "site.localhost",
  POSTGRES_DB: "gym",
  POSTGRES_USER: "gym",
  POSTGRES_PASSWORD: "e2e-database-password",
  JWT_SIGNING_KEY: "end-to-end-tests-signing-key-0123456789abcdef",
  SITE_CODE_SECRET: siteCodeSecret,
  SITE_JWT_SIGNING_KEY: "end-to-end-tests-site-signing-key-0123456789",
  SEED_OWNER_USERNAME: owner.userName,
  SEED_OWNER_PASSWORD: owner.password,
  // Its own image tag and network, so a local "gym-prod" smoke test keeps its own. Outside
  // 172.16.0.0/12 and 192.168.0.0/16, which Docker hands out by itself to any project that names no
  // range: on 1405/10/03 another project's network had taken this one's and the stack did not start.
  TAG: "e2e",
  GYM_SUBNET: "10.202.0.0/24",
};

const compose = [
  "compose",
  "--project-name",
  "gym-e2e",
  "-f",
  "docker-compose.prod.yml",
  "-f",
  "web/e2e/compose.e2e.yml",
];

function run(command: string, args: string[]) {
  execFileSync(command, args, { cwd: repoRoot, env: environment, stdio: "inherit" });
}

/** Builds the images and the migration bundle, migrates an empty database and starts the stack. */
export function startStack() {
  // The same bundle deploy/release.sh builds; artifacts/ is git-ignored.
  run("dotnet", [
    "ef",
    "migrations",
    "bundle",
    "--self-contained",
    "-r",
    "linux-x64",
    "--force",
    "--configuration",
    "Release",
    "--project",
    "src/Gym.Infrastructure",
    "--startup-project",
    "src/Gym.Api",
    "-o",
    "artifacts/efbundle",
  ]);

  // Left over from a run that was stopped before its teardown.
  run("docker", [...compose, "down", "--volumes", "--remove-orphans"]);

  run("docker", [...compose, "build"]);
  run("docker", [...compose, "up", "--detach", "--wait", "postgres"]);
  // As on the server: the API never migrates at startup (deploy/server.sh).
  run("docker", [...compose, "run", "--rm", "migrate"]);
  run("docker", [...compose, "up", "--detach", "--wait", "--wait-timeout", "180"]);
}

/**
 * Fills the stack's empty database with the made-up gym of `admin seed-demo` (roadmap Phase 12),
 * for the screenshots. `Demo__Allowed` is given to this one command only: the image runs as
 * Production, where the demo is refused without it, and the gym's server never sets it.
 */
export function seedDemo() {
  run("docker", [
    ...compose,
    "run",
    "--rm",
    "-T",
    "-e",
    "Demo__Allowed=true",
    "api",
    "admin",
    "seed-demo",
  ]);
}

/** Stops the stack and deletes its database. */
export function stopStack() {
  run("docker", [...compose, "down", "--volumes", "--remove-orphans"]);
}

/** One value from the stack's database, for a test that needs what only the database holds. */
export function queryValue(sql: string): string {
  return execFileSync(
    "docker",
    [...compose, "exec", "-T", "postgres", "psql", "-U", "gym", "-d", "gym", "-tAc", sql],
    { cwd: repoRoot, env: environment, encoding: "utf8" },
  ).trim();
}

/**
 * The code the fake SMS would have carried to a phone (stored as `+989…`). It is never logged or
 * stored (BUSINESS_RULES.md §15), so a test computes it as the API does (HmacSignInCodes):
 * HMAC-SHA256 of the phone and the row's seed under the stack's SITE_CODE_SECRET, its first 8
 * bytes modulo 100 000.
 */
export function signInCode(storedPhone: string): string {
  const seed = queryValue(
    `select code_seed from sign_in_codes where phone_number = '${storedPhone}'`,
  );
  const mac = createHmac("sha256", siteCodeSecret).update(`${storedPhone}:${seed}`).digest();

  return (mac.readBigUInt64BE(0) % 100_000n).toString().padStart(5, "0");
}
