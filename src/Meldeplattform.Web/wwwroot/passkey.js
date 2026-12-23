window.MeldeplattformPasskeys = {
    ensureFormHandler(formId, handlerName) {
        const form = document.getElementById(formId);
        let handler = form.querySelector('input[name="_handler"]');
        if (!handler) {
            handler = document.createElement("input");
            handler.type = "hidden";
            handler.name = "_handler";
            form.appendChild(handler);
        }
        handler.value = handlerName;
    },

    submitPasswordLogin(formId) {
        this.ensureFormHandler(formId, "password-login");
        document.getElementById(formId).submit();
    },

    isDevelopmentEnvironment() {
        return ["localhost", "127.0.0.1", "::1"].includes(window.location.hostname);
    },

    async parseErrorResponse(response) {
        let payload = null;
        const contentType = response.headers.get("content-type") ?? "";
        if (contentType.includes("application/json")) {
            payload = await response.json();
        } else {
            payload = await response.text();
        }

        const errorMessage = typeof payload === "string"
            ? payload
            : payload?.error ?? payload?.message ?? "Unbekannter Fehler.";

        return { status: response.status, message: errorMessage };
    },

    throwFriendlyError(error) {
        if (error?.status === 403) {
            throw new Error("Session abgelaufen, bitte aktualisieren Sie die Seite.");
        }
        if (error?.status === 400) {
            throw new Error(`Validierungsfehler: ${error.message}`);
        }
        if (error?.status === 500) {
            throw new Error("Ein Serverfehler ist aufgetreten. Bitte Support kontaktieren.");
        }
        if (error?.status === 429) {
            throw new Error("Zu viele Versuche. Bitte später erneut versuchen.");
        }

        throw new Error(error?.message ?? "Ein unerwarteter Fehler ist aufgetreten.");
    },

    async copyRecoveryCode(recoveryCode) {
        await navigator.clipboard.writeText(recoveryCode);
        window.setTimeout(async () => {
            try {
                await navigator.clipboard.writeText("");
            } catch {
                // Clipboard reset is best-effort only.
            }
        }, 10_000);
    },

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
            const error = await this.parseErrorResponse(response);
            if (this.isDevelopmentEnvironment()) {
                console.error("Passkey request-options failed:", error);
            }
            this.throwFriendlyError(error);
        }

        const optionsJson = await response.json();
        const options = PublicKeyCredential.parseRequestOptionsFromJSON(optionsJson);
        let credential;
        try {
            credential = await navigator.credentials.get({ publicKey: options });
        } catch (error) {
            if (this.isDevelopmentEnvironment()) {
                console.error("Passkey sign-in challenge failed:", error);
            }
            throw error;
        }
        if (!credential) {
            return;
        }

        document.getElementById(credentialElementId).value = JSON.stringify(credential);
        this.ensureFormHandler(formId, "passkey-login");
        form.submit();
    },

    async initiatePasskeyLogin(formId, credentialElementId) {
        await this.signIn("passkey-username", formId, credentialElementId);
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
            const error = await this.parseErrorResponse(response);
            if (this.isDevelopmentEnvironment()) {
                console.error("Passkey creation-options failed:", error);
            }
            this.throwFriendlyError(error);
        }

        const optionsJson = await response.json();
        const options = PublicKeyCredential.parseCreationOptionsFromJSON(optionsJson);
        let credential;
        try {
            credential = await navigator.credentials.create({ publicKey: options });
        } catch (error) {
            if (this.isDevelopmentEnvironment()) {
                console.error("Passkey attestation failed:", error);
            }
            throw error;
        }
        if (!credential) {
            return;
        }

        document.getElementById(credentialElementId).value = JSON.stringify(credential);
        this.ensureFormHandler(formId, "passkey-create");
        form.submit();
    }
};
