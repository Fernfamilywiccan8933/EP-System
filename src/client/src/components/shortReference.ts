export function shortReference(id: string) {
  return id.length <= 12 ? id : id.slice(0, 8) + '…'
}
