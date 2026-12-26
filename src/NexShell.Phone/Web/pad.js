"use strict";
// The trackpad: one finger moves, taps click, two fingers scroll, as on a MacBook.

// Keeps one connection open. While the network stalls, movement adds up instead of queueing behind itself.
function padLink({ secret, session, post, lost }) {
  const WINDOW = 8, LIMIT = 1000, STALE = 1500;
  let socket, challenge, sequence = 0, seen = 0, wanted = false, failures = 0, retry, pending = false, timer;
  let queue = [], heard = 0;
  const usesSocket = () => failures < 2 && typeof WebSocket === "function";

  function connect() {
    clearTimeout(retry);
    if (!wanted || socket || !usesSocket()) return;
    const next = socket = new WebSocket(`${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/pad`);
    next.binaryType = "arraybuffer";
    challenge = undefined;
    sequence = seen = 0;
    let worked = false;
    next.onmessage = event => {
      if (socket !== next) return;
      try {
        if (!challenge) {
          challenge = new Uint8Array(event.data);
          write("ping", 0, 0);
          return;
        }
        seen = secret ? Seal.received(secret, event.data, challenge).s : JSON.parse(new TextDecoder().decode(event.data)).s;
        worked = true;
        heard = performance.now();
        failures = 0;
        lost(false);
        flush();
      } catch { next.close(); }
    };
    next.onclose = () => {
      if (socket !== next) return;
      socket = undefined;
      if (!worked) failures++;
      if (!wanted) return;
      lost(usesSocket());
      // After two failures the single requests take over, and the socket gets another chance later.
      retry = setTimeout(() => { failures = Math.min(failures, 1); connect(); }, usesSocket() ? 400 : 5000);
      if (!usesSocket()) flush();
    };
  }

  function write(action, x, y) {
    if (sequence === seen) heard = performance.now();
    const head = { s: ++sequence, a: action, x, y };
    // The first frame carries the session and so proves the key.
    if (sequence === 1 && secret) head.k = session();
    socket.send(secret ? Seal.single(secret, head, challenge) : new TextEncoder().encode(JSON.stringify(head)));
  }

  const moving = action => action === "move" || action === "scroll";
  const round = value => Math.round(value * 1000) / 1000;
  const clamp = (value, limit) => Math.max(-limit, Math.min(limit, value));

  // Takes what fits into one message and leaves the rest in place.
  function take() {
    const item = queue[0];
    if (!moving(item.action)) return queue.shift();
    const limit = item.action === "move" ? LIMIT : 20;
    const part = { action: item.action, x: round(clamp(item.x, limit)), y: round(clamp(item.y, limit)) };
    item.x -= part.x;
    item.y -= part.y;
    if (Math.abs(item.x) < .001 && Math.abs(item.y) < .001) queue.shift();
    return part;
  }

  // A click that waited out a dead network must not fire later. A release always goes.
  function expire() {
    const oldest = performance.now() - STALE;
    queue = queue.filter(item => item.action === "up" || item.at > oldest);
  }

  let inFlight = false, posted = 0;
  function flush() {
    pending = false;
    expire();
    // A connection that stopped answering is replaced instead of waiting for the system to notice.
    if (socket && challenge && sequence > seen && performance.now() - heard > 2000) {
      const dead = socket;
      socket = undefined;
      dead.close();
    }
    if (socket?.readyState === 1 && challenge) {
      while (queue.length && sequence - seen < WINDOW && socket.bufferedAmount < 4096) {
        const next = take();
        write(next.action, next.x, next.y);
      }
    } else if (!usesSocket()) fallback();
    else connect();
  }

  // Without a WebSocket one request at a time keeps the order.
  async function fallback() {
    if (inFlight || !queue.length) return;
    const wait = posted + 30 - performance.now();
    if (wait > 0) { clearTimeout(timer); timer = setTimeout(fallback, wait); return; }
    inFlight = true;
    posted = performance.now();
    const next = take();
    try { await post(next); lost(false); }
    catch (error) { if (!error.status) lost(true); }
    inFlight = false;
    if (queue.length) flush();
  }

  return {
    push(action, x = 0, y = 0) {
      const last = queue[queue.length - 1];
      if (moving(action)) {
        if (last?.action === action) { last.x += x; last.y += y; last.at = performance.now(); }
        else queue.push({ action, x, y, at: performance.now() });
        // Everything that happens within one frame of the screen travels together.
        if (!pending) { pending = true; requestAnimationFrame(flush); }
      } else {
        if (action === "hold" && last) return;
        queue.push({ action, x, y, at: performance.now() });
        flush();
      }
    },
    open() { if (wanted) return; wanted = true; failures = 0; connect(); },
    close() {
      wanted = false;
      clearTimeout(retry);
      clearTimeout(timer);
      // What is already decided, such as letting go of the button, still leaves.
      if (socket?.readyState === 1 && challenge) for (const item of queue.splice(0)) { if (item.action === "up") write("up", 0, 0); }
      socket?.close();
      socket = undefined;
      queue = [];
    }
  };
}

// Turns fingers into pointer actions.
function padGestures(surface, { push, speed, used }) {
  const SLOP = 6, TAP = 260, AGAIN = 180, HOLD = 250, SWIPE = 55, NOTCH = 40, FRICTION = 325;
  const fingers = new Map(), dots = new Map();
  let gesture, click, holdTimer, keepAlive, glide;
  // For measurements: how far the pointer was asked to travel.
  const total = window.padTotal = { x: 0, y: 0 };

  const ease = value => { const v = Math.max(0, Math.min(1, value)); return v * v * (3 - 2 * v); };
  // Slow fingers aim precisely, fast ones cross the screen. Speed is in CSS pixels per millisecond.
  const gain = velocity => speed() * (.8 + 2.4 * ease((velocity - .1) / 1.4));

  function move(x, y) {
    total.x += x;
    total.y += y;
    push("move", x, y);
  }
  function sendClick() {
    if (!click) return;
    clearTimeout(click);
    click = undefined;
    push("left");
  }
  function dragStart() {
    clearTimeout(holdTimer);
    gesture.mode = "drag";
    push("down");
    keepAlive = setInterval(() => push("hold"), 400);
    surface.classList.add("dragging");
  }
  function dragEnd() {
    clearInterval(keepAlive);
    surface.classList.remove("dragging");
    push("up");
  }
  function stopGlide() {
    if (!glide) return false;
    cancelAnimationFrame(glide);
    glide = undefined;
    return true;
  }
  function startGlide(vx, vy) {
    let last = performance.now(), end = last + 2500;
    const step = now => {
      const time = Math.max(0, Math.min(50, now - last)), fade = Math.exp(-time / FRICTION);
      last = now;
      push("scroll", vx * time, vy * time);
      vx *= fade;
      vy *= fade;
      glide = now < end && Math.hypot(vx, vy) > .0008 ? requestAnimationFrame(step) : undefined;
    };
    glide = requestAnimationFrame(step);
  }

  function dot(id, event) {
    let node = dots.get(id);
    if (!node) {
      node = document.createElement("i");
      node.className = "dot";
      surface.append(node);
      dots.set(id, node);
    }
    const box = surface.getBoundingClientRect();
    node.style.transform = `translate(${event.clientX - box.left}px, ${event.clientY - box.top}px)`;
  }
  function removeDot(id) {
    const node = dots.get(id);
    if (!node) return;
    dots.delete(id);
    node.classList.add("gone");
    setTimeout(() => node.remove(), 220);
  }

  function abort() {
    clearTimeout(holdTimer);
    clearTimeout(click);
    click = undefined;
    stopGlide();
    if (gesture?.mode === "drag") dragEnd();
    gesture = undefined;
    fingers.clear();
    for (const id of [...dots.keys()]) removeDot(id);
    surface.classList.remove("touched");
  }

  surface.addEventListener("pointerdown", event => {
    if (event.button > 0) return;
    // Safari sometimes swallows the end of a touch. A first finger means that no other is down.
    if (event.isPrimary && fingers.size) abort();
    event.preventDefault();
    try { surface.setPointerCapture(event.pointerId); } catch { }
    const stopped = stopGlide();
    if (!fingers.size) {
      const again = click !== undefined;
      clearTimeout(click);
      click = undefined;
      gesture = { start: event.timeStamp, most: 0, moved: false, mode: undefined, again, stopped, held: [0, 0], swipe: [0, 0], velocity: 0, vx: 0, vy: 0, last: event.timeStamp };
      // A second tap that stays down takes hold of what is under the pointer.
      if (again) holdTimer = setTimeout(() => { if (gesture && !gesture.moved && fingers.size === 1) dragStart(); }, HOLD);
    }
    fingers.set(event.pointerId, { x: event.clientX, y: event.clientY, startX: event.clientX, startY: event.clientY, time: event.timeStamp });
    gesture.most = Math.max(gesture.most, fingers.size);
    if (fingers.size > 1 && gesture.mode !== "drag") {
      clearTimeout(holdTimer);
      // The first tap was a tap of its own after all.
      if (gesture.again) { gesture.again = false; push("left"); }
    }
    surface.classList.add("touched");
    dot(event.pointerId, event);
  });

  surface.addEventListener("pointermove", event => {
    const finger = fingers.get(event.pointerId);
    if (!finger || !gesture) return;
    dot(event.pointerId, event);
    // Browsers list the positions in between only on HTTPS pages.
    const all = event.getCoalescedEvents?.();
    for (const step of all?.length ? all : [event]) {
      const dx = step.clientX - finger.x, dy = step.clientY - finger.y;
      const time = Math.max(4, step.timeStamp - finger.time);
      finger.x = step.clientX;
      finger.y = step.clientY;
      finger.time = step.timeStamp;
      if (!dx && !dy) continue;
      const travel = Math.hypot(finger.x - finger.startX, finger.y - finger.startY);
      if (gesture.most === 1) pointer(dx, dy, Math.hypot(dx, dy) / time, travel);
      else {
        if (travel > SLOP * 1.6) gesture.moved = true;
        // Lifting one of two fingers must not make the pointer jump.
        if (gesture.mode === "drag") { if (event.isPrimary) move(dx * speed(), dy * speed()); }
        else if (fingers.size < 2) continue;
        else if (gesture.most === 2) scroll(dx / 2, dy / 2, step.timeStamp);
        else swipe(dx / fingers.size, dy / fingers.size);
      }
    }
  });

  function pointer(dx, dy, velocity, travel) {
    gesture.velocity = gesture.velocity ? (gesture.velocity + velocity) / 2 : velocity;
    const factor = gain(gesture.velocity);
    if (!gesture.moved) {
      // Held back until it is clear that this is no tap, then it all counts.
      gesture.held[0] += dx * factor;
      gesture.held[1] += dy * factor;
      if (travel <= SLOP) return;
      gesture.moved = true;
      if (gesture.again && gesture.mode !== "drag") dragStart();
      move(...gesture.held);
    } else move(dx * factor, dy * factor);
  }

  // Positive scroll values turn the wheel up and right. The content follows the fingers.
  function scroll(dx, dy, now) {
    if (!gesture.moved) { gesture.held[0] += dx; gesture.held[1] += dy; return; }
    if (gesture.mode !== "scroll") {
      gesture.mode = "scroll";
      dx += gesture.held[0];
      dy += gesture.held[1];
      const ax = Math.abs(dx), ay = Math.abs(dy);
      gesture.axis = ax > 2 * ay ? "x" : ay > 2 * ax ? "y" : "";
    }
    const time = Math.max(8, now - gesture.last);
    gesture.last = now;
    const boost = 1 + ease((Math.hypot(dx, dy) / time - .2) / 1.2);
    const x = gesture.axis === "y" ? 0 : -dx / NOTCH * boost, y = gesture.axis === "x" ? 0 : dy / NOTCH * boost;
    // Both fingers report one after the other, so the pace is taken over a whole frame of the screen.
    gesture.sumX = (gesture.sumX || 0) + x;
    gesture.sumY = (gesture.sumY || 0) + y;
    gesture.since ??= now - 16;
    if (now - gesture.since >= 12) {
      gesture.vx = gesture.vx / 3 + gesture.sumX / (now - gesture.since) * 2 / 3;
      gesture.vy = gesture.vy / 3 + gesture.sumY / (now - gesture.since) * 2 / 3;
      gesture.sumX = gesture.sumY = 0;
      gesture.since = now;
    }
    push("scroll", x, y);
  }

  function swipe(dx, dy) {
    if (gesture.mode === "swipe") return;
    const sum = gesture.swipe;
    sum[0] += dx;
    sum[1] += dy;
    const [x, y] = sum;
    if (Math.hypot(x, y) < SWIPE) return;
    gesture.mode = "swipe";
    // Fingers to the left bring the desktop on the right, as on a Mac.
    if (Math.abs(x) > Math.abs(y)) push(x < 0 ? "nextdesk" : "prevdesk");
    else if (y < 0) push("taskview");
    used();
  }

  surface.addEventListener("pointerup", event => {
    if (!fingers.delete(event.pointerId) || !gesture) return;
    removeDot(event.pointerId);
    if (fingers.size) return;
    surface.classList.remove("touched");
    clearTimeout(holdTimer);
    const done = gesture, short = event.timeStamp - done.start < TAP;
    gesture = undefined;
    if (done.mode === "drag") { dragEnd(); used(); return; }
    if (!done.moved && short && !done.stopped) {
      if (done.most === 1) {
        if (done.again) push("double");
        else click = setTimeout(sendClick, AGAIN);
      } else if (done.most === 2) push("right");
      else return;
      surface.classList.remove("clicked");
      void surface.offsetWidth;
      surface.classList.add("clicked");
      navigator.vibrate?.(8);
      used();
      return;
    }
    if (done.again) push("left");
    if (done.mode === "scroll" && event.timeStamp - done.last < 90 && Math.hypot(done.vx, done.vy) > .004) startGlide(done.vx, done.vy);
    if (done.moved) used();
  });
  const cancelled = event => { if (fingers.has(event.pointerId)) abort(); };
  surface.addEventListener("pointercancel", cancelled);
  surface.addEventListener("lostpointercapture", cancelled);
  // Keeps Safari from zooming, selecting or going back while a finger is on the surface.
  for (const type of ["touchstart", "touchmove", "gesturestart", "contextmenu", "dblclick"])
    surface.addEventListener(type, event => event.preventDefault(), { passive: false });
  return { abort };
}
