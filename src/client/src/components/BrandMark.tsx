export function BrandMark({ size }: { size: number }) {
  return <img className="brand-mark" src={`${import.meta.env.BASE_URL}brand-mark.png`}
    alt="" width={size} height={size} />
}
