import { expect, Page, test } from '@playwright/test';

// The API runs on a temporary copy of data/ (playwright.config.ts), so the tests may change it

function row(page: Page, name: string) {
  return page.getByRole('row').filter({ has: page.getByRole('rowheader', { name, exact: true }) });
}

test('lists the panel types with numbers formatted for German readers', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1, name: 'Module' })).toBeVisible();

  await expect(row(page, 'Standard 430').getByRole('cell')).toHaveText([
    '1.750',
    '1.100',
    '430',
    '22,3',
    '21,5',
    '95,00',
    /Bearbeiten/,
  ]);
});

test('creates, edits and deletes a panel type', async ({ page }) => {
  const name = `E2E ${Date.now()}`;
  await page.goto('/module');

  await page.getByLabel('Name', { exact: true }).fill(name);
  await page.getByLabel('Breite (mm)').fill('1100');
  await page.getByLabel('Höhe (mm)').fill('2000');
  await page.getByLabel('Leistung (Wp)').fill('500');
  await page.getByLabel('Gewicht (kg)').fill('24.5');
  await page.getByLabel('Preis netto (€)').fill('1234.5');
  await page.getByRole('button', { name: 'Speichern' }).click();

  await expect(page.getByRole('status')).toHaveText(`„${name}“ wurde gespeichert.`);
  await expect(row(page, name).getByRole('cell')).toHaveText([
    '2.000',
    '1.100',
    '500',
    '22,7',
    '24,5',
    '1.234,50',
    /Bearbeiten/,
  ]);

  await page.getByLabel('Leistung (Wp)').fill('550');
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(row(page, name).getByRole('cell').nth(3)).toHaveText('25,0');

  await row(page, name).getByRole('button', { name: 'Löschen' }).click();
  await expect(row(page, name)).toContainText('Wirklich löschen?');
  await row(page, name).getByRole('button', { name: 'Ja, löschen' }).click();

  await expect(page.getByRole('status')).toHaveText(`„${name}“ wurde gelöscht.`);
  await expect(row(page, name)).toBeHidden();
  await expect(page.getByRole('heading', { level: 2, name: 'Neues Modul' })).toBeVisible();
});

test('shows the messages of the backend at the fields', async ({ page }) => {
  await page.goto('/module');

  await page.getByLabel('Name', { exact: true }).fill('standard 430');
  await page.getByRole('button', { name: 'Speichern' }).click();

  await expect(page.getByLabel('Name', { exact: true })).toHaveAccessibleDescription(
    'Es gibt bereits ein Modul mit diesem Namen.',
  );
  await expect(page.getByLabel('Breite (mm)')).toHaveAccessibleDescription(
    'Bitte geben Sie die Breite an.',
  );

  await page.getByLabel('Breite (mm)').fill('1100');
  await expect(page.getByLabel('Breite (mm)')).toHaveAccessibleDescription('');
});
