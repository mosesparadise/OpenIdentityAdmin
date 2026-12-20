# Management v1

A bounded authenticated collection supports filtering and continuation. A separate single-target POST requires an observed revision, current permission and fresh proof. No generic query language, remote URL, custom rule or credential payload is accepted. Browser writes additionally require the established CSRF boundary. Errors use the existing finite problem vocabulary.
