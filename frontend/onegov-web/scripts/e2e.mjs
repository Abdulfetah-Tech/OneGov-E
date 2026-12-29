import assert from 'node:assert/strict';
import { createHmac } from 'node:crypto';
import { chromium } from 'playwright';

const baseUrl = (process.env.ONEGOV_BASE_URL ?? 'http://127.0.0.1:8080').replace(/\/+$/, '');
const developmentPassword = 'Dev-Only-Password-1';

async function waitForApi() {
  for (let attempt = 0; attempt < 60; attempt++) {
    try {
      const response = await fetch(`${baseUrl}/health/ready`);
      if (response.ok) {
        return;
      }
    } catch {
      // The stack may still be starting.
    }

    await new Promise((resolve) => setTimeout(resolve, 1000));
  }

  throw new Error(`OneGov did not become ready at ${baseUrl}`);
}

async function postJson(path, body, accessToken) {
  const response = await fetch(`${baseUrl}/api/v1${path}`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
    },
    body: JSON.stringify(body),
  });

  if (!response.ok) {
    throw new Error(`POST ${path} failed with HTTP ${response.status}`);
  }

  return response.status === 204 ? undefined : response.json();
}

function decodeBase32(value) {
  const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';
  const normalized = value.replace(/[\s=-]/g, '').toUpperCase();
  let bits = '';

  for (const character of normalized) {
    const digit = alphabet.indexOf(character);
    assert.notEqual(digit, -1, 'MFA setup returned an invalid secret');
    bits += digit.toString(2).padStart(5, '0');
  }

  const bytes = [];
  for (let offset = 0; offset + 8 <= bits.length; offset += 8) {
    bytes.push(Number.parseInt(bits.slice(offset, offset + 8), 2));
  }
  return Buffer.from(bytes);
}

function totp(secret) {
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30_000)));
  const digest = createHmac('sha1', decodeBase32(secret)).update(counter).digest();
  const offset = digest[digest.length - 1] & 0x0f;
  const value =
    ((digest[offset] & 0x7f) << 24) |
    ((digest[offset + 1] & 0xff) << 16) |
    ((digest[offset + 2] & 0xff) << 8) |
    (digest[offset + 3] & 0xff);

  return String(value % 1_000_000).padStart(6, '0');
}

async function enableStaffMfa(email) {
  const login = await postJson('/auth/login', { email, password: developmentPassword });
  const enrollment = await postJson(
    '/auth/mfa/enroll',
    { password: developmentPassword },
    login.accessToken,
  );
  await postJson(
    '/auth/mfa/confirm',
    { code: totp(enrollment.sharedKey) },
    login.accessToken,
  );
  return enrollment.sharedKey;
}

async function signInStaff(page, email, sharedKey) {
  await page.goto(`${baseUrl}/sign-in`);
  await page.getByLabel('Email address').fill(email);
  await page.getByLabel('Password').fill(developmentPassword);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  const code = page.getByLabel('Verification code');
  try {
    await code.waitFor({ timeout: 5000 });
  } catch {
    const message = await page.locator('[role="alert"]').first().textContent().catch(() => null);
    throw new Error(`MFA challenge did not appear on ${page.url()}; message: ${message ?? 'none'}`);
  }
  await code.fill(totp(sharedKey));
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await page.getByRole('link', { name: 'Workbench' }).waitFor();
}

async function run() {
  await waitForApi();
  const browser = await chromium.launch({ headless: true });

  try {
    const page = await browser.newPage();
    const email = `e2e-${crypto.randomUUID()}@example.test`;
    const password = 'Citizen-E2E-Password-8!';

    await page.goto(`${baseUrl}/register`);
    await page.getByLabel('Full name').fill('E2E Citizen');
    await page.getByLabel('Email address').fill(email);
    await page.getByLabel('Password', { exact: true }).fill(password);
    await page.getByLabel('Confirm password').fill(password);
    await page.getByRole('button', { name: 'Create account' }).click();
    await page.waitForURL(/\/account$/);

    await page.goto(`${baseUrl}/services/TAX-FILING`);
    await page.getByRole('heading', { name: 'Digital tax filing (sample)' }).waitFor();
    await page.getByRole('button', { name: 'Start application' }).click();
    await page.waitForURL(/\/applications\/[0-9a-f-]{36}$/i);
    const applicationUrl = page.url();

    await page.getByLabel('Taxpayer Identification Number (TIN)').fill('1234567890');
    await page.getByLabel('Tax year (Ethiopian calendar)').selectOption('2018');
    await page.getByLabel('Employment income (Birr)').fill('1000');
    await page.getByRole('button', { name: 'Save' }).click();
    await page.getByText('Saved.', { exact: true }).waitFor();
    await page.getByRole('button', { name: 'Submit' }).click();
    await page.getByText('Submitted', { exact: true }).waitFor();

    const reference = (await page.locator('h1').innerText()).trim();
    assert.notEqual(reference, 'Draft', 'submission should receive a reference number');

    const officerKey = await enableStaffMfa('officer@example.test');
    const approverKey = await enableStaffMfa('approver@example.test');

    await page.getByRole('button', { name: 'Sign out' }).click();
    await signInStaff(page, 'officer@example.test', officerKey);
    await page.getByRole('link', { name: 'Workbench' }).click();
    await page.getByRole('heading', { name: 'Staff workbench' }).waitFor();
    await page.getByRole('link', { name: 'Open queue' }).first().click();
    await page.getByRole('link', { name: reference }).click();
    await page.getByRole('button', { name: 'Start review' }).click();
    await page.getByText('Under review', { exact: true }).waitFor();

    await page.getByRole('button', { name: 'Sign out' }).click();
    await signInStaff(page, 'approver@example.test', approverKey);
    await page.goto(applicationUrl);
    await page.getByRole('button', { name: 'Approve' }).click();
    await page.getByText('Approved', { exact: true }).waitFor();
  } finally {
    await browser.close();
  }

  console.log('OneGov full-stack E2E passed: citizen submission, MFA staff review, and approval.');
}

await run();
