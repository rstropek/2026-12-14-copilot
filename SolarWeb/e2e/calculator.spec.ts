import { expect, test } from '@playwright/test';

test('adds two numbers through all layers', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1, name: 'Rechner' })).toBeVisible();

  await page.getByLabel('Erste Zahl').fill('1200');
  await page.getByLabel('Zweite Zahl').fill('34');

  await expect(page.getByRole('status')).toHaveText('Summe: 1.234');
});

test('shows a message when the sum exceeds the limit, until the numbers are fixed', async ({
  page,
}) => {
  await page.goto('/');

  await page.getByLabel('Erste Zahl').fill('1000000');
  await page.getByLabel('Zweite Zahl').fill('1');
  await expect(page.getByRole('alert')).toHaveText('Bitte prüfen Sie Ihre Eingaben.');

  await page.getByLabel('Zweite Zahl').fill('0');
  await expect(page.getByRole('status')).toHaveText('Summe: 1.000.000');
  await expect(page.getByRole('alert')).toBeHidden();
});
