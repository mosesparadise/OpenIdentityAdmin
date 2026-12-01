namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Runs the public client in the registered tab. Browser fetch and Web Crypto own the origin, CORS checks and S256 proof.</summary>
internal static class PublicBrowserProtocol
{
    internal const string Begin = """
        async ({ issuer, client, callback }) => {
            const encode = bytes => btoa(String.fromCharCode(...bytes)).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
            const random = () => encode(crypto.getRandomValues(new Uint8Array(32)));
            const state = random(), nonce = random(), verifier = random();
            const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(verifier));
            const url = new URL('/connect/authorize', issuer);
            url.search = new URLSearchParams({client_id: client, redirect_uri: callback, response_type: 'code', scope: 'openid',
                code_challenge_method: 'S256', code_challenge: encode(new Uint8Array(digest)), state, nonce});
            sessionStorage.setItem('pending', JSON.stringify({state, verifier, client, callback, issuer}));
            return {url: url.href, nonce};
        }
        """;

    internal const string Redeem = """
        async () => {
            const saved = JSON.parse(sessionStorage.getItem('pending'));
            sessionStorage.removeItem('pending');
            const uri = new URL(location.href);
            history.replaceState(null, '', uri.pathname);
            const query = uri.searchParams;
            if (!saved || uri.origin + uri.pathname !== saved.callback || uri.hash || query.size !== 3 ||
                !query.get('code') || query.get('iss') !== saved.issuer || query.get('state') !== saved.state)
                throw new Error('Public browser callback correlation failed.');
            const token = await fetch(new URL('/connect/token', saved.issuer), {
                mode: 'cors', credentials: 'omit', redirect: 'error', method: 'POST',
                body: new URLSearchParams({grant_type: 'authorization_code', client_id: saved.client,
                    redirect_uri: saved.callback, code: query.get('code'), code_verifier: saved.verifier})
            });
            if (token.type !== 'cors' || token.status !== 200) throw new Error('Browser token exchange failed.');
            const tokens = await token.json();
            const response = await fetch(new URL('/connect/userinfo', saved.issuer), {
                mode: 'cors', credentials: 'omit', redirect: 'error', headers: {Authorization: 'Bearer ' + tokens.access_token}
            });
            if (response.type !== 'cors' || response.status !== 200) throw new Error('Browser UserInfo failed.');
            const body = await response.json();
            if (Object.keys(body).length !== 1 || typeof body.sub !== 'string') throw new Error('Unexpected UserInfo claims.');
            return JSON.stringify({tokens, subject: body.sub});
        }
        """;
}
