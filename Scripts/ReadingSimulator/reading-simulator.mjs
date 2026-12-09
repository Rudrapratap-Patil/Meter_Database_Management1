import amqp from "amqplib";

const api = (process.env.MDMS_API_URL ?? "http://localhost:5046").replace(/\/$/, "");
const email = process.env.SIMULATOR_EMAIL;
const password = process.env.SIMULATOR_PASSWORD;
const rabbitUrl = process.env.RABBITMQ_URL;
const queue = process.env.RABBITMQ_READING_QUEUE ?? "mdms.meter-readings";
if (!email || !password) throw new Error("Set SIMULATOR_EMAIL and SIMULATOR_PASSWORD to an Enterprise or Zone Admin account.");

const login = await fetch(`${api}/api/auth/login`, {
  method: "POST", headers: { "content-type": "application/json" },
  body: JSON.stringify({ email, password })
});
if (!login.ok) throw new Error(`MDMS login failed (${login.status}).`);
const { accessToken, role } = await login.json();
if (!["EnterpriseAdmin", "ZoneAdmin"].includes(role)) throw new Error("The simulator account must be an Enterprise Admin or Zone Admin.");
let token = accessToken;
let tokenIssuedAt = Date.now();
const authHeaders = () => ({ authorization: `Bearer ${token}` });
async function refreshTokenIfNeeded() {
  if (Date.now() - tokenIssuedAt < 10 * 60 * 1000) return;
  const response = await fetch(`${api}/api/auth/login`, {
    method: "POST", headers: { "content-type": "application/json" },
    body: JSON.stringify({ email, password })
  });
  if (!response.ok) throw new Error(`MDMS token refresh failed (${response.status}).`);
  ({ accessToken: token } = await response.json());
  tokenIssuedAt = Date.now();
}

const meters = [];
for (let page = 1; ; page++) {
  const meterResponse = await fetch(`${api}/api/meters?page=${page}&pageSize=100&sortBy=number`, { headers: authHeaders() });
  if (!meterResponse.ok) throw new Error(`Could not load authorized meters (${meterResponse.status}).`);
  const meterPage = await meterResponse.json();
  const items = meterPage.items ?? meterPage.Items ?? [];
  meters.push(...items);
  const pageCount = meterPage.pageCount ?? meterPage.PageCount;
  if (!items.length || (pageCount !== undefined && page >= pageCount) || (pageCount === undefined && items.length < 100)) break;
}
const activeMeters = meters.filter((meter) => meter.isActive ?? meter.IsActive);
if (!activeMeters.length) throw new Error("No active meters are available in the signed-in user's scope.");

let connection;
let channel;
if (rabbitUrl) {
  connection = await amqp.connect(rabbitUrl);
  channel = await connection.createConfirmChannel();
  await channel.assertQueue(queue, { durable: true });
  console.log(`Publishing readings to RabbitMQ queue ${queue}. Ctrl+C to stop.`);
} else {
  console.log("RABBITMQ_URL is unset; posting readings directly to the authenticated MDMS API.");
}

const registers = new Map(activeMeters.map((meter) => [meter.id ?? meter.Id, Number(meter.lastReading ?? meter.LastReading ?? 0)]));
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const uniform = (min, max) => min + Math.random() * (max - min);
const hourFactor = (hour) => 0.45 + 0.55 * (0.5 + 0.5 * Math.sin(((hour - 7) / 24) * Math.PI * 2));

async function simulateMeter(meter) {
  const id = meter.id ?? meter.Id;
  while (true) {
  const id = meter.id ?? meter.Id;
  const now = new Date();
  const seconds = uniform(10, 30);
  if (Math.random() < 0.07) {
    console.log(`Simulated reading gap for meter ${id}.`);
    await sleep(seconds * 1000);
    continue;
  }
  const dailyPattern = hourFactor(now.getHours());
  let delta = (seconds / 86400) * uniform(12, 30) * dailyPattern * uniform(0.85, 1.15);
  if (Math.random() < 0.025) delta += uniform(3, 12);
  const registerKwh = Number((registers.get(id) + delta).toFixed(3));
  registers.set(id, registerKwh);
  const message = { meterId: id, timestampUtc: now.toISOString(), registerKwh, consumptionKwh: delta, source: "Simulator" };

  if (channel) {
    channel.sendToQueue(queue, Buffer.from(JSON.stringify(message)), { persistent: true, contentType: "application/json" });
    await channel.waitForConfirms();
  } else {
    await refreshTokenIfNeeded();
    const response = await fetch(`${api}/api/readings`, {
      method: "POST", headers: { ...authHeaders(), "content-type": "application/json" }, body: JSON.stringify(message)
    });
    if (!response.ok && response.status !== 409) console.error(`Reading for meter ${id} rejected (${response.status}).`);
  }
  console.log(`${now.toISOString()} meter=${id} register=${registerKwh.toFixed(3)} kWh`);
  await sleep(seconds * 1000);
  }
}

await Promise.all(activeMeters.map((meter) => simulateMeter(meter)));
