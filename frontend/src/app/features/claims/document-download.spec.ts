import { describe, expect, it } from 'vitest';
import { isExternalSasDownload } from './document-download';

describe('document download handling', () => {
  it('opens absolute SAS links directly but routes relative local links through authenticated fetch', () => {
    expect(isExternalSasDownload('http://127.0.0.1:10000/container/file?sig=example')).toBe(true);
    expect(isExternalSasDownload('/api/claims/claim-id/documents/document-id')).toBe(false);
    expect(isExternalSasDownload(null)).toBe(false);
  });
});
