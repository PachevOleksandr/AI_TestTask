export function isExternalSasDownload(downloadUrl: string | null | undefined): boolean {
  return /^https?:\/\//i.test(downloadUrl ?? '');
}
