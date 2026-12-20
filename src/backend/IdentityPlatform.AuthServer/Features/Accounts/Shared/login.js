(() => {
  "use strict";
  const password = document.getElementById("password");
  const toggle = document.getElementById("show-password");
  if (password && toggle && toggle.dataset.hideLabel) {
    const revealLabel = toggle.textContent;
    function mask() {
      password.type = "password";
      toggle.textContent = revealLabel;
    }
    window.addEventListener("pagehide", mask);
    toggle.hidden = false;
    toggle.addEventListener("click", () => {
      if (password.type === "password") {
        password.type = "text";
        toggle.textContent = toggle.dataset.hideLabel;
      } else mask();
    });
  }
  document.getElementById("error-summary")?.focus();
  const form = document.getElementById("login-form");
  const submit = document.getElementById("submit");
  if (form && submit?.dataset.busyLabel && submit.hasAttribute("aria-label")) {
    const ready = submit.textContent;
    const name = submit.getAttribute("aria-label");
    function setSubmit(text, accessibleName) {
      submit.textContent = text;
      submit.setAttribute("aria-label", accessibleName);
    }
    form.addEventListener("submit", () => setSubmit(submit.dataset.busyLabel, submit.dataset.busyLabel));
    window.addEventListener("pageshow", () => setSubmit(ready, name));
  }
  const sensitiveAccountPage = document.querySelector("[data-account-secret]") !== null;
  window.addEventListener("pagehide", () => {
    document.querySelectorAll("[data-account-secret]").forEach(element => element.remove());
  });
  window.addEventListener("pageshow", event => {
    if (event.persisted && sensitiveAccountPage) location.replace("/account/administrator/security");
  });
  const ordinaryAccount = document.querySelector("[data-ordinary-account]");
  if (ordinaryAccount) {
    window.addEventListener("pagehide", () => ordinaryAccount.remove());
    window.addEventListener("pageshow", event => { if (event.persisted) location.replace("/account"); });
  }
  const continuation = document.getElementById("continue-link");
  if (continuation && continuation.origin === location.origin) location.replace(continuation.href);
})();

(() => {
  "use strict";
  const form = document.querySelector("form[data-passkey]");
  if (!form) return;
  const create = form.dataset.passkey === "create";
  const api = window.PublicKeyCredential;
  const parse = create ? api?.parseCreationOptionsFromJSON : api?.parseRequestOptionsFromJSON;
  const button = form.querySelector(".primary");
  const error = form.querySelector("[role=alert]");
  let busy = false;
  form.addEventListener("submit", async event => {
    if (busy) {
      event.preventDefault();
      return;
    }
    if (event.submitter?.name === "Remove") return;
    event.preventDefault();
    busy = true;
    button.disabled = true;
    error.hidden = true;
    try {
      const publicKey = parse.call(api, JSON.parse(form.dataset.options));
      const result = create ? await navigator.credentials.create({ publicKey }) : await navigator.credentials.get({ publicKey });
      const response = document.createElement("input");
      response.type = "hidden";
      response.name = "Credential";
      response.value = JSON.stringify(result.toJSON());
      form.append(response);
      form.submit();
    } catch {
      busy = false;
      button.disabled = false;
      error.hidden = false;
      error.focus();
    }
  });
  if (navigator.credentials && parse && api.prototype.toJSON) {
    form.querySelector("[data-unsupported]").hidden = true;
    button.hidden = false;
  }
})();
