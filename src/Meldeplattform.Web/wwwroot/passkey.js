window.MeldeplattformPasskeys = {
    async signIn(usernameElementId, formId, credentialElementId) {
        if (!window.PublicKeyCredential ||
            typeof PublicKeyCredential.parseRequestOptionsFromJSON !== "function") {
            throw new Error("Passkeys werden von diesem Browser nicht unterstützt.");
        }

        const form = document.getElementById(formId);
        const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value;
        const username = document.getElementById(usernameElementId)?.value ?? "";
        const headers = token
            ? { "RequestVerificationToken": token, "Content-Type": "application/json" }
            : { "Content-Type": "application/json" };

        const response = await fetch(
            `/auth/passkey/request-options?username=${encodeURIComponent(username)}`,
            { method: "POST", credentials: "include", headers });
        if (!response.ok) {
            throw new Error("Passkey-Optionen konnten nicht erstellt werden.");
        }

        const optionsJson = await response.json();
        const options = PublicKeyCredential.parseRequestOptionsFromJSON(optionsJson);
        const credential = await navigator.credentials.get({ publicKey: options });
        if (!credential) {
            return;
        }

        document.getElementById(credentialElementId).value = JSON.stringify(credential);
        form.submit();
    },

    async create(formId, credentialElementId) {
        if (!window.PublicKeyCredential ||
            typeof PublicKeyCredential.parseCreationOptionsFromJSON !== "function") {
            throw new Error("Passkeys werden von diesem Browser nicht unterstützt.");
        }

        const form = document.getElementById(formId);
        const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value;
        const headers = token
            ? { "RequestVerificationToken": token, "Content-Type": "application/json" }
            : { "Content-Type": "application/json" };

        const response = await fetch("/auth/passkey/creation-options", {
            method: "POST",
            credentials: "include",
            headers
        });
        if (!response.ok) {
            throw new Error("Passkey-Erstellungsoptionen konnten nicht geladen werden.");
        }

        const optionsJson = await response.json();
        const options = PublicKeyCredential.parseCreationOptionsFromJSON(optionsJson);
        const credential = await navigator.credentials.create({ publicKey: options });
        if (!credential) {
            return;
        }

        document.getElementById(credentialElementId).value = JSON.stringify(credential);
        form.submit();
    }
};
