export function migrationOptions(files, fields, cultures, mappings, policy, fallback) {
  return {
    files, fields, cultures,
    cultureMap: Object.fromEntries(cultures.filter(culture => mappings[culture]?.trim()).map(culture => [culture, mappings[culture].trim()])),
    skipMissing: policy === 'skip',
    fallback: policy === 'fallback' ? fallback : null
  };
}
