import { request as httpsRequest } from "node:https";

import type { Page } from "@playwright/test";

/** The status the page's own host gives a path, asked from inside the page (as siteApp.spec.ts). */
export function statusOf(page: Page, path: string): Promise<number> {
  return page.evaluate(`fetch("${path}").then((response) => response.status)`) as Promise<number>;
}

/**
 * The status Caddy and the API give a path sent exactly as written, the way a hand-made request
 * would, past the URL cleaning every browser and Playwright's own request do. Sent to this
 * machine's port 443 with the host's name, since Node may not resolve *.localhost by itself.
 */
export function rawStatus(host: string, path: string): Promise<number> {
  return new Promise((resolve, reject) => {
    const request = httpsRequest(
      {
        host: "127.0.0.1",
        port: 443,
        path,
        method: "GET",
        servername: host,
        headers: { Host: host },
        // Caddy signs these names with its own local authority.
        rejectUnauthorized: false,
      },
      (response) => {
        response.resume();
        resolve(response.statusCode ?? 0);
      },
    );
    request.on("error", reject);
    request.end();
  });
}
