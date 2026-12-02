const clamp = (value, min, max) => Math.max(min, Math.min(max, value));

export function advanceMotion(car, input, dt) {
  const acceleration = input.brake ? -9 : input.throttle ? 4.8 : -1.6;
  const speed = clamp(car.speed + dt * acceleration, 0, 10.5);
  return {
    speed,
    position: car.position + speed * dt,
    x: clamp(car.x + (input.steer || 0) * dt * Math.min(2.4, speed * 0.42), -2.7, 2.7),
  };
}

export function interpolateMotion(samples, time) {
  const first = samples[0];
  const last = samples.at(-1);
  if (time <= first.serverTime) return first;
  for (let i = 1; i < samples.length; i++) {
    const next = samples[i];
    if (time > next.serverTime) continue;
    const previous = samples[i - 1];
    const t = (time - previous.serverTime) / (next.serverTime - previous.serverTime);
    return {
      position: previous.position + (next.position - previous.position) * t,
      x: previous.x + (next.x - previous.x) * t,
      speed: previous.speed + (next.speed - previous.speed) * t,
    };
  }
  const extra = clamp((time - last.serverTime) / 1000, 0, 0.18);
  return { ...last, position: last.position + last.speed * extra };
}
