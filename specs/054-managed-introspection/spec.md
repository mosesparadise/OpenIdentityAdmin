# M07-C · Authenticated access-token introspection

FR-09, NFR-02 and NFR-08. The approved v0.2 repository review requires a separate audience-bound registration. An API can ask the issuer whether a presented managed access token is currently usable for that API. Other tokens yield only an inactive result. Clients without this explicit authority cannot inspect even invalid tokens. No new permission on an existing registration.
