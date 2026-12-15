// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A small JSON Schema (draft-07) validator for the kit tests, so that the tests need no dependency. It supports exactly the
 * keywords the two schemas of the kit use and throws on any other validation keyword, so a schema change cannot pass unchecked.
 * @param validate - Returns the list of error texts of a value against a schema; an empty list means valid
 */

const ANNOTATIONS = new Set(['$schema', '$id', 'title', 'description', '$comment', 'definitions', 'default', 'examples']);
const KEYWORDS = new Set([
  '$ref', 'type', 'const', 'enum', 'required', 'properties', 'additionalProperties', 'propertyNames', 'items', 'minItems',
  'maxItems', 'uniqueItems', 'minLength', 'maxLength', 'minimum', 'maximum', 'maxProperties', 'pattern', 'oneOf', 'anyOf',
  'allOf', 'not', 'if', 'then', 'else',
]);

const typeOf = (value) => {
  if (value === null) return 'null';
  if (Array.isArray(value)) return 'array';
  if (Number.isInteger(value)) return 'integer';
  return typeof value;
};

const matchesType = (value, type) => {
  const actual = typeOf(value);
  return actual === type || (type === 'number' && actual === 'integer');
};

const same = (left, right) => JSON.stringify(left) === JSON.stringify(right);

const resolve = (root, ref) => {
  if (!ref.startsWith('#/')) throw new Error(`unsupported $ref ${ref}`);
  return ref.slice(2).split('/').reduce((node, part) => node[part], root);
};

const check = (root, schema, value, path, errors) => {
  if (schema === true) return;
  if (schema === false) {
    errors.push(`${path}: not allowed`);
    return;
  }
  for (const key of Object.keys(schema)) {
    if (!KEYWORDS.has(key) && !ANNOTATIONS.has(key)) throw new Error(`unsupported keyword ${key}`);
  }
  if (schema.$ref !== undefined) {
    check(root, resolve(root, schema.$ref), value, path, errors);
    return;
  }
  if (schema.type !== undefined) {
    const types = Array.isArray(schema.type) ? schema.type : [schema.type];
    if (!types.some((type) => matchesType(value, type))) {
      errors.push(`${path}: expected ${types.join('|')}, got ${typeOf(value)}`);
      return;
    }
  }
  if (schema.const !== undefined && !same(schema.const, value)) errors.push(`${path}: must be ${JSON.stringify(schema.const)}`);
  if (schema.enum !== undefined && !schema.enum.some((option) => same(option, value))) {
    errors.push(`${path}: must be one of ${schema.enum.join(', ')}`);
  }
  if (typeof value === 'string') {
    if (schema.minLength !== undefined && [...value].length < schema.minLength) errors.push(`${path}: shorter than ${schema.minLength}`);
    if (schema.maxLength !== undefined && [...value].length > schema.maxLength) errors.push(`${path}: longer than ${schema.maxLength}`);
    if (schema.pattern !== undefined && !new RegExp(schema.pattern, 'u').test(value)) errors.push(`${path}: does not match ${schema.pattern}`);
  }
  if (typeof value === 'number') {
    if (schema.minimum !== undefined && value < schema.minimum) errors.push(`${path}: below ${schema.minimum}`);
    if (schema.maximum !== undefined && value > schema.maximum) errors.push(`${path}: above ${schema.maximum}`);
  }
  if (Array.isArray(value)) {
    if (schema.minItems !== undefined && value.length < schema.minItems) errors.push(`${path}: fewer than ${schema.minItems} items`);
    if (schema.maxItems !== undefined && value.length > schema.maxItems) errors.push(`${path}: more than ${schema.maxItems} items`);
    if (schema.uniqueItems && new Set(value.map((item) => JSON.stringify(item))).size !== value.length) errors.push(`${path}: items are not unique`);
    if (schema.items !== undefined) value.forEach((item, index) => check(root, schema.items, item, `${path}[${index}]`, errors));
  }
  if (typeOf(value) === 'object') {
    const keys = Object.keys(value);
    for (const required of schema.required ?? []) {
      if (!(required in value)) errors.push(`${path}: missing ${required}`);
    }
    if (schema.maxProperties !== undefined && keys.length > schema.maxProperties) errors.push(`${path}: more than ${schema.maxProperties} properties`);
    const declared = schema.properties ?? {};
    for (const key of keys) {
      const child = `${path}.${key}`;
      if (schema.propertyNames !== undefined) check(root, schema.propertyNames, key, `${child} (name)`, errors);
      if (key in declared) check(root, declared[key], value[key], child, errors);
      else if (schema.additionalProperties === false) errors.push(`${child}: not allowed`);
      else if (typeof schema.additionalProperties === 'object') check(root, schema.additionalProperties, value[key], child, errors);
    }
  }
  const count = (list) => list.filter((option) => {
    const nested = [];
    check(root, option, value, path, nested);
    return nested.length === 0;
  }).length;
  if (schema.oneOf !== undefined && count(schema.oneOf) !== 1) errors.push(`${path}: must match exactly one alternative`);
  if (schema.anyOf !== undefined && count(schema.anyOf) === 0) errors.push(`${path}: must match one alternative`);
  for (const option of schema.allOf ?? []) check(root, option, value, path, errors);
  if (schema.not !== undefined && count([schema.not]) !== 0) errors.push(`${path}: matches a forbidden shape`);
  if (schema.if !== undefined) {
    const branch = count([schema.if]) === 1 ? schema.then : schema.else;
    if (branch !== undefined) check(root, branch, value, path, errors);
  }
};

export const validate = (schema, value) => {
  const errors = [];
  check(schema, schema, value, '$', errors);
  return errors;
};
