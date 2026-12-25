/**
 * Leaves the app for the payment's address, as the server gave it. On its own so a test can see
 * where the member would go: the test browser cannot leave a page.
 */
export function leaveForPayment(payUrl: string): void {
  window.location.assign(payUrl);
}
