// Sends the member on to the bank (roadmap 17.3, BUSINESS_RULES.md §17). The app opens this page with
// the payment's authority after the «#», which no browser sends to a server. The authority chooses
// between Zarinpal's two addresses, written here, and nothing else: whatever somebody puts in a link
// to this page, it leads nowhere but to Zarinpal.
// A file, not an inline script: the public site's Content-Security-Policy allows 'self' only.

const startPay = {
  A: "https://payment.zarinpal.com/pg/StartPay/",
  S: "https://sandbox.zarinpal.com/pg/StartPay/",
};

function show(name) {
  for (const part of document.querySelectorAll("[data-pay]")) {
    part.hidden = part.dataset.pay !== name;
  }
}

function go() {
  const authority = window.location.hash.slice(1);

  if (/^[AS][0-9A-Za-z]{19,49}$/.test(authority)) {
    const address = startPay[authority[0]] + authority;
    // The link is for a browser that does not follow the line after it.
    document.querySelector("[data-pay-link]").href = address;
    show("going");
    // In this page's place, so «back» at the bank leads to the app and not here, where it would be
    // sent to the bank again.
    window.location.replace(address);
    return;
  }

  // Caddy answers the return from the bank with this page while the API is not answering.
  show(window.location.pathname.endsWith("/return") ? "late" : "empty");
}

go();
// The same tab opened with another payment changes only what is after the «#», which loads nothing.
window.addEventListener("hashchange", go);
