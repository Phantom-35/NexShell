"use strict";
// ChaCha20-Poly1305 (RFC 8439). Browsers offer their own encryption only on HTTPS pages, the home network has none.
const Seal = (() => {
  const FRAME = 65536, TAG = 16, NAME = 8, LAST = 0x80000000;
  const TO_COMPUTER = 1, TO_PHONE = 2;
  const words = bytes => new Uint32Array(bytes.slice().buffer);

  function block(state, out) {
    let [a0,a1,a2,a3,b0,b1,b2,b3,c0,c1,c2,c3,d0,d1,d2,d3] = state;
    for (let i = 0; i < 10; i++) {
      a0 = a0 + b0 | 0; d0 ^= a0; d0 = d0 << 16 | d0 >>> 16; c0 = c0 + d0 | 0; b0 ^= c0; b0 = b0 << 12 | b0 >>> 20;
      a0 = a0 + b0 | 0; d0 ^= a0; d0 = d0 << 8 | d0 >>> 24; c0 = c0 + d0 | 0; b0 ^= c0; b0 = b0 << 7 | b0 >>> 25;
      a1 = a1 + b1 | 0; d1 ^= a1; d1 = d1 << 16 | d1 >>> 16; c1 = c1 + d1 | 0; b1 ^= c1; b1 = b1 << 12 | b1 >>> 20;
      a1 = a1 + b1 | 0; d1 ^= a1; d1 = d1 << 8 | d1 >>> 24; c1 = c1 + d1 | 0; b1 ^= c1; b1 = b1 << 7 | b1 >>> 25;
      a2 = a2 + b2 | 0; d2 ^= a2; d2 = d2 << 16 | d2 >>> 16; c2 = c2 + d2 | 0; b2 ^= c2; b2 = b2 << 12 | b2 >>> 20;
      a2 = a2 + b2 | 0; d2 ^= a2; d2 = d2 << 8 | d2 >>> 24; c2 = c2 + d2 | 0; b2 ^= c2; b2 = b2 << 7 | b2 >>> 25;
      a3 = a3 + b3 | 0; d3 ^= a3; d3 = d3 << 16 | d3 >>> 16; c3 = c3 + d3 | 0; b3 ^= c3; b3 = b3 << 12 | b3 >>> 20;
      a3 = a3 + b3 | 0; d3 ^= a3; d3 = d3 << 8 | d3 >>> 24; c3 = c3 + d3 | 0; b3 ^= c3; b3 = b3 << 7 | b3 >>> 25;
      a0 = a0 + b1 | 0; d3 ^= a0; d3 = d3 << 16 | d3 >>> 16; c2 = c2 + d3 | 0; b1 ^= c2; b1 = b1 << 12 | b1 >>> 20;
      a0 = a0 + b1 | 0; d3 ^= a0; d3 = d3 << 8 | d3 >>> 24; c2 = c2 + d3 | 0; b1 ^= c2; b1 = b1 << 7 | b1 >>> 25;
      a1 = a1 + b2 | 0; d0 ^= a1; d0 = d0 << 16 | d0 >>> 16; c3 = c3 + d0 | 0; b2 ^= c3; b2 = b2 << 12 | b2 >>> 20;
      a1 = a1 + b2 | 0; d0 ^= a1; d0 = d0 << 8 | d0 >>> 24; c3 = c3 + d0 | 0; b2 ^= c3; b2 = b2 << 7 | b2 >>> 25;
      a2 = a2 + b3 | 0; d1 ^= a2; d1 = d1 << 16 | d1 >>> 16; c0 = c0 + d1 | 0; b3 ^= c0; b3 = b3 << 12 | b3 >>> 20;
      a2 = a2 + b3 | 0; d1 ^= a2; d1 = d1 << 8 | d1 >>> 24; c0 = c0 + d1 | 0; b3 ^= c0; b3 = b3 << 7 | b3 >>> 25;
      a3 = a3 + b0 | 0; d2 ^= a3; d2 = d2 << 16 | d2 >>> 16; c1 = c1 + d2 | 0; b0 ^= c1; b0 = b0 << 12 | b0 >>> 20;
      a3 = a3 + b0 | 0; d2 ^= a3; d2 = d2 << 8 | d2 >>> 24; c1 = c1 + d2 | 0; b0 ^= c1; b0 = b0 << 7 | b0 >>> 25;
    }
    out[0] = a0 + state[0]; out[1] = a1 + state[1]; out[2] = a2 + state[2]; out[3] = a3 + state[3];
    out[4] = b0 + state[4]; out[5] = b1 + state[5]; out[6] = b2 + state[6]; out[7] = b3 + state[7];
    out[8] = c0 + state[8]; out[9] = c1 + state[9]; out[10] = c2 + state[10]; out[11] = c3 + state[11];
    out[12] = d0 + state[12]; out[13] = d1 + state[13]; out[14] = d2 + state[14]; out[15] = d3 + state[15];
  }

  function stream(state, data) {
    const padded = new Uint8Array(Math.ceil(data.length / 64) * 64), pad = new Uint32Array(16);
    padded.set(data);
    const view = new Uint32Array(padded.buffer);
    state[12] = 1;
    for (let at = 0; at < view.length; at += 16) {
      block(state, pad);
      state[12]++;
      for (let i = 0; i < 16; i++) view[at + i] ^= pad[i];
    }
    return padded.subarray(0, data.length);
  }

  // Thirteen bits per limb keep every sum below 2^53.
  function limbs(b, at, top, out) {
    const t0 = b[at] | b[at+1] << 8, t1 = b[at+2] | b[at+3] << 8, t2 = b[at+4] | b[at+5] << 8, t3 = b[at+6] | b[at+7] << 8;
    const t4 = b[at+8] | b[at+9] << 8, t5 = b[at+10] | b[at+11] << 8, t6 = b[at+12] | b[at+13] << 8, t7 = b[at+14] | b[at+15] << 8;
    out[0] += t0 & 0x1fff; out[1] += (t0 >>> 13 | t1 << 3) & 0x1fff; out[2] += (t1 >>> 10 | t2 << 6) & 0x1fff;
    out[3] += (t2 >>> 7 | t3 << 9) & 0x1fff; out[4] += (t3 >>> 4 | t4 << 12) & 0x1fff; out[5] += t4 >>> 1 & 0x1fff;
    out[6] += (t4 >>> 14 | t5 << 2) & 0x1fff; out[7] += (t5 >>> 11 | t6 << 5) & 0x1fff; out[8] += (t6 >>> 8 | t7 << 8) & 0x1fff;
    out[9] += t7 >>> 5 | top;
  }

  function tag(state, bound, data) {
    state[12] = 0;
    const once = new Uint32Array(16);
    block(state, once);
    const key = new Uint8Array(once.buffer);
    for (const i of [3, 7, 11, 15]) key[i] &= 15;
    for (const i of [4, 8, 12]) key[i] &= 252;
    const r = new Float64Array(10), h = new Float64Array(10), d = new Float64Array(10), s = new Float64Array(20);
    limbs(key, 0, 0, r);
    for (let i = 0; i < 10; i++) { s[i] = 5 * r[i]; s[i + 10] = r[i]; }
    const absorb = (bytes, at) => {
      limbs(bytes, at, 2048, h);
      const h0 = h[0], h1 = h[1], h2 = h[2], h3 = h[3], h4 = h[4], h5 = h[5], h6 = h[6], h7 = h[7], h8 = h[8], h9 = h[9];
      let carry = 0;
      for (let i = 0; i < 10; i++) {
        const sum = carry + h0*s[i+10] + h1*s[i+9] + h2*s[i+8] + h3*s[i+7] + h4*s[i+6] + h5*s[i+5] + h6*s[i+4] + h7*s[i+3] + h8*s[i+2] + h9*s[i+1];
        carry = Math.floor(sum / 8192);
        d[i] = sum - carry * 8192;
      }
      d[0] += carry * 5;
      carry = Math.floor(d[0] / 8192);
      d[0] -= carry * 8192;
      d[1] += carry;
      h.set(d);
    };
    const part = bytes => {
      const whole = bytes.length & ~15;
      for (let at = 0; at < whole; at += 16) absorb(bytes, at);
      if (whole < bytes.length) {
        const rest = new Uint8Array(16);
        rest.set(bytes.subarray(whole));
        absorb(rest, 0);
      }
    };
    part(bound);
    part(data);
    const sizes = new Uint8Array(16), view = new DataView(sizes.buffer);
    view.setUint32(0, bound.length, true);
    view.setUint32(8, data.length, true);
    absorb(sizes, 0);
    let sum = 0n, pad = 0n;
    for (let i = 9; i >= 0; i--) sum = (sum << 13n) + BigInt(h[i]);
    for (let i = 31; i >= 16; i--) pad = pad << 8n | BigInt(key[i]);
    sum = sum % ((1n << 130n) - 5n) + pad;
    const result = new Uint8Array(TAG);
    for (let i = 0; i < TAG; i++) { result[i] = Number(sum & 255n); sum >>= 8n; }
    return result;
  }

  function prepare(key, name, number) {
    const state = new Uint32Array(16);
    state.set([0x61707865, 0x3320646e, 0x79622d32, 0x6b206574]);
    state.set(words(key), 4);
    state.set(words(name), 13);
    state[15] = number;
    return state;
  }
  function bind(length, direction, request) {
    const bound = new Uint8Array(13);
    new DataView(bound.buffer).setUint32(0, length, true);
    bound[4] = direction;
    if (request) bound.set(request, 5);
    return bound;
  }
  function close(key, name, number, data, last, direction, request) {
    const length = (data.length | (last ? LAST : 0)) >>> 0, state = prepare(key, name, number);
    const frame = new Uint8Array(4 + data.length + TAG);
    new DataView(frame.buffer).setUint32(0, length, true);
    const cipher = stream(state, data);
    frame.set(cipher, 4);
    frame.set(tag(state, bind(length, direction, request), cipher), 4 + data.length);
    return frame;
  }
  function open(key, name, number, frame, length, direction, request) {
    const state = prepare(key, name, number), cipher = frame.subarray(0, frame.length - TAG);
    const expected = tag(state, bind(length, direction, request), cipher);
    let difference = 0;
    for (let i = 0; i < TAG; i++) difference |= expected[i] ^ frame[cipher.length + i];
    if (difference) throw new Error("changed message");
    return stream(state, cipher);
  }
  const breathe = () => new Promise(resolve => setTimeout(resolve));

  // A large file is sealed in steps so that the page keeps reacting.
  async function message(key, head, body, direction = TO_COMPUTER, request) {
    const name = crypto.getRandomValues(new Uint8Array(NAME)), size = body ? body.size ?? body.length : 0;
    const parts = [name, close(key, name, 0, new TextEncoder().encode(JSON.stringify({ ...head, size })), size === 0, direction, request)];
    let number = 1;
    for (let at = 0; at < size; at += 16 * FRAME) {
      const step = body.size === undefined ? body.subarray(at, at + 16 * FRAME) : new Uint8Array(await body.slice(at, at + 16 * FRAME).arrayBuffer());
      for (let i = 0; i < step.length; i += FRAME)
        parts.push(close(key, name, number++, step.subarray(i, i + FRAME), at + i + FRAME >= size, direction, request));
      if (size > 16 * FRAME) await breathe();
    }
    return { name, data: new Blob(parts) };
  }
  async function read(key, buffer, direction, request) {
    const bytes = new Uint8Array(buffer), view = new DataView(buffer), name = bytes.subarray(0, NAME), parts = [];
    let at = NAME, number = 0, head, last = false;
    while (!last) {
      const length = view.getUint32(at, true), size = (length & 0x7fffffff) >>> 0;
      if (size > FRAME || at + 4 + size + TAG > bytes.length) throw new Error("incomplete message");
      const data = open(key, name, number, bytes.subarray(at + 4, at + 4 + size + TAG), length, direction, request);
      if (number++ === 0) head = JSON.parse(new TextDecoder().decode(data)); else parts.push(data);
      last = length >= LAST;
      at += 4 + size + TAG;
      if (number % 32 === 0) await breathe();
    }
    return { head, body: new Blob(parts) };
  }
  // The trackpad sends one small frame per step and cannot wait. Request is the value of its connection.
  function single(key, head, request) {
    const name = crypto.getRandomValues(new Uint8Array(NAME));
    const frame = close(key, name, 0, new TextEncoder().encode(JSON.stringify(head)), true, TO_COMPUTER, request);
    const whole = new Uint8Array(NAME + frame.length);
    whole.set(name);
    whole.set(frame, NAME);
    return whole;
  }
  function received(key, buffer, request) {
    const bytes = new Uint8Array(buffer), length = new DataView(buffer).getUint32(NAME, true);
    const data = open(key, bytes.subarray(0, NAME), 0, bytes.subarray(NAME + 4), length, TO_PHONE, request);
    return JSON.parse(new TextDecoder().decode(data));
  }
  return { message, single, received, answer: (key, buffer, request) => read(key, buffer, TO_PHONE, request) };
})();
