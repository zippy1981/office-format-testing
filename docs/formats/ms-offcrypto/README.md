# MS-OFFCRYPTO research notes

Source: [MS-OFFCRYPTO: Office Document Cryptography Structure](https://learn.microsoft.com/en-us/openspecs/office_file_formats/ms-offcrypto/)

- Protocol revision read: v20260217 (released 2026-02-17). PDF of 119 pages. Page numbers are the spec's printed page numbers.
- Scope: how encrypted `.doc` and `.xls` files store their keys. Only the binary-format parts are summarised here. The OOXML parts (Agile, Standard) are out of scope for now.
- Status: the binary RC4 and CryptoAPI sections are read. The XOR obfuscation (2.3.7) is listed, not read.

## Document map

| Spec section | Printed page | What it covers |
| --- | --- | --- |
| 2.3.5 Binary RC4 CryptoAPI encryption | 53 | Header, key generation, verifier |
| 2.3.6 Binary RC4 encryption | 58 | Header, key derivation, verifier |
| 2.3.6.2 Encryption key derivation | 59 | MD5 derivation from password and salt |
| 2.3.7 XOR obfuscation | (see the spec) | Method 2 and the password verifier |

## Binary RC4 encryption (2.3.6, page 58)

- The header is stored unencrypted in the first `lKey` bytes of the Table stream. Its fields are:
  - EncryptionVersionInfo: vMajor `0x0001`, vMinor `0x0001`.
  - Salt (16 bytes): random.
  - EncryptedVerifier (16 bytes), and EncryptedVerifierHash (16 bytes): both 40-bit RC4 encrypted.
- Key derivation (2.3.6.2, page 59): `H0 = MD5(password)`. Take the first 5 bytes of H0, concatenate the 16-byte salt, and repeat that 21-byte value 16 times to fill a 336-byte buffer. `H1 = MD5(buffer)`. The key for block number `b` is the first 128 bits of `MD5(first 5 bytes of H1 + b)`.
- The rest of the Table stream and the WordDocument stream after byte 68 are encrypted in 512-byte blocks, and the block number restarts at 0 for each stream (MS-DOC 2.2.6.2).

## Binary RC4 CryptoAPI encryption (2.3.5, page 53)

- The header (2.3.5.1, page 53) is an EncryptionVersionInfo, a 4-byte Flags copy, an EncryptionHeaderSize, an EncryptionHeader, and an EncryptionVerifier. The EncryptionHeader must have AlgID `0x6801` (RC4) and AlgIDHash `0x8004` (SHA-1).
- Key generation is in 2.3.5.2 (page 54). Verification is in 2.3.5.6 (page 57).

## Relevance to this project

- The dump already reports `fEncrypted` and does not read FIB fields past byte 68 (MS-DOC 2.2.6). That is correct.
- A password-aware reader is not planned. The corpus encrypted samples (`poi/PasswordProtected.doc`, `poi/password_password_cryptoapi.doc`) are for the "cannot read" case.

## Open items

- Read 2.3.7 (XOR obfuscation) before claiming support for `fObfuscated` files.
- Decide whether password decryption is in scope. It is not in Phase 1.
