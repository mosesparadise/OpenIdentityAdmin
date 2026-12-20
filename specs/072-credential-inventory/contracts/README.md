# Inventory read

GET `/api/v1/key-inventory` and `/bff/api/v1/key-inventory` require keys.read. No body, query, caching or mutation. Success includes the observation, capture time and bounded rows. Problem responses distinguish malformed requests, authentication, permission denial and unavailability without describing storage. Both reference viewers consume the same generated document for each surface.
