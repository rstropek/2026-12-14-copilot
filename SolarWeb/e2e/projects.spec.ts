import { expect, Page, test } from '@playwright/test';

// The API runs on a temporary copy of data/ (playwright.config.ts), so the tests may change it

function row(page: Page, name: string) {
  return page.getByRole('row').filter({ has: page.getByRole('rowheader', { name, exact: true }) });
}

test('lists the committed projects with number and power of their panels', async ({ page }) => {
  await page.goto('/projekte');
  await expect(page.getByRole('heading', { level: 1, name: 'Projekte' })).toBeVisible();

  await expect(row(page, 'Einfamilienhaus Huber').getByRole('cell')).toHaveText([
    'Familie Huber',
    'Satteldachhaus',
    '12',
    '5,16',
    /Löschen/,
  ]);
  await expect(row(page, 'Neubau Wagner').getByRole('cell')).toHaveText([
    '',
    'Walmdachhaus',
    '0',
    '0,00',
    /Löschen/,
  ]);
});

test('refuses to delete a panel type that a project uses', async ({ page }) => {
  await page.goto('/module');

  await row(page, 'Standard 430').getByRole('button', { name: 'Löschen' }).click();
  await row(page, 'Standard 430').getByRole('button', { name: 'Ja, löschen' }).click();

  await expect(page.getByRole('alert')).toHaveText(
    '„Standard 430“ wird im Projekt „Einfamilienhaus Huber“ verwendet und kann nicht gelöscht werden.',
  );
  await expect(row(page, 'Standard 430')).toBeVisible();
});

test('creates a project, places panels, changes the house and deletes it', async ({ page }) => {
  const name = `E2E ${Date.now()}`;
  await page.goto('/projekte');

  await page.getByLabel('Name', { exact: true }).fill(name);
  await page.getByLabel('Haus').selectOption({ label: 'Satteldachhaus' });
  await page.getByRole('button', { name: 'Anlegen' }).click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  await expect(page).toHaveURL(/\/projekte\/e2e-\d+$/);

  await page.getByRole('button', { name: 'Modul hinzufügen' }).click();
  await page.getByRole('combobox', { name: 'Modul 1' }).selectOption({ label: 'XXL 600' });
  await page.getByRole('combobox', { name: 'Dachfläche 1' }).selectOption({ label: 'Dach Nord' });
  await page.getByRole('spinbutton', { name: 'x (mm) 1' }).fill('1200');
  await page.getByRole('spinbutton', { name: 'y (mm) 1' }).fill('300');
  await page.getByRole('combobox', { name: 'Ausrichtung 1' }).selectOption({ label: 'Querformat' });
  await page.getByRole('button', { name: 'Modul hinzufügen' }).click();
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.getByRole('status')).toHaveText(`„${name}“ wurde gespeichert.`);

  await page.reload();
  await expect(page.getByRole('combobox', { name: 'Modul 2' })).toHaveValue('xxl-600');
  await expect(page.getByRole('combobox', { name: 'Dachfläche 1' })).toHaveValue('roof-north');
  await expect(page.getByRole('spinbutton', { name: 'x (mm) 1' })).toHaveValue('1200');
  await expect(page.getByRole('combobox', { name: 'Ausrichtung 2' })).toHaveValue('Landscape');

  await page.getByLabel('Haus').selectOption({ label: 'Walmdachhaus' });
  await expect(
    page.getByText('Beim Wechsel zu „Walmdachhaus“ werden alle 2 Module entfernt.'),
  ).toBeVisible();
  await page.getByRole('button', { name: 'Haus wechseln und Module entfernen' }).click();
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.getByRole('status')).toHaveText(`„${name}“ wurde gespeichert.`);

  await page.getByRole('link', { name: 'Alle Projekte' }).click();
  await expect(row(page, name).getByRole('cell')).toHaveText([
    '',
    'Walmdachhaus',
    '0',
    '0,00',
    /Löschen/,
  ]);
  await row(page, name).getByRole('button', { name: 'Löschen' }).click();
  await row(page, name).getByRole('button', { name: 'Ja, löschen' }).click();
  await expect(page.getByRole('status')).toHaveText(`„${name}“ wurde gelöscht.`);
  await expect(row(page, name)).toBeHidden();
});
