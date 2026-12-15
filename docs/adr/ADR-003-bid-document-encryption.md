# ADR-003 Bid document encryption

## Decision

For the local university demo, the API stores the two envelope PDFs as AES-256-GCM ciphertext in PostgreSQL. The database stores a random nonce and a 16-byte authentication tag with each ciphertext. The encryption also authenticates the document identity, supplier, government entity, tender, and envelope. Keeping the ciphertext and metadata in one database lets a successful upload and its audit entry commit together.

The demo uses one deployment-wide key stored outside the database and repository. Per-entity keys, KMS-backed key wrapping, and online rotation are deferred pending the university's key custody decision. Use a different key for each environment. Keep the key separately from database backups. Restoring a backup requires its original key.

## Local setup

Provision a key once in a trusted PowerShell session and save it in your secret store. Reuse that value when starting the API. This command creates and assigns a new key without printing it.

```powershell
$env:BidDocuments__EncryptionKey = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
```

The upload and download endpoints require a valid key. Use HTTPS for deployments beyond local development.

## Access and scope

The supplier API accepts one PDF per envelope as a bounded request body. It checks the PDF signature. Structural validation and malware scanning are deferred. Downloads are attachments and go through the authenticated API.

The owner can read its draft and submitted files. Final submission requires both envelope files and makes them immutable. Assigned committee members can download submitted technical PDFs after the officer formally releases the technical envelopes. Financial PDFs remain sealed from the committee. Older final receipts created before Day 5 retain their original status and may have no files.

Successful uploads and authorized downloads write audit events with actor, entity, tender, document, envelope, outcome, IP, and correlation ID. Download events include the bid ID when one exists and commit before the API sends file bytes. Requests rejected by authentication or authorization produce no file-access audit entry.
