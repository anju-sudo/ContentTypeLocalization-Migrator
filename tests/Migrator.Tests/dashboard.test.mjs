import test from 'node:test';
import assert from 'node:assert/strict';
import { migrationOptions } from '../../src/Migrator.Umbraco/wwwroot/options.mjs';

test('unchecked choices are excluded and regional mappings are explicit', () => {
  assert.deepEqual(migrationOptions(['x.config'], ['tabs'], ['en-US', 'da-DK'], { 'en-US': 'en', 'da-DK': '' }, 'fallback', 'en-US'), {
    files: ['x.config'], fields: ['tabs'], cultures: ['en-US', 'da-DK'], cultureMap: { 'en-US': 'en' }, skipMissing: false, fallback: 'en-US'
  });
});

test('skip does not carry an old fallback', () => {
  const options = migrationOptions([], [], ['en-US'], {}, 'skip', 'en-US');
  assert.equal(options.fallback, null);
  assert.equal(options.skipMissing, true);
  assert.deepEqual(options.files, []);
});
