import { expect, Locator, Page, test } from '@playwright/test';

// The API runs on a temporary copy of data/ (playwright.config.ts), so the tests may change it

function row(page: Page, name: string) {
  return page.getByRole('row').filter({ has: page.getByRole('rowheader', { name, exact: true }) });
}

/** With pointer events in steps, like a hand: the editor has no drag-and-drop library. */
async function drag(page: Page, source: Locator, target: Locator): Promise<void> {
  const from = await source.boundingBox();
  const to = await target.boundingBox();
  if (!from || !to) {
    throw new Error('Not visible');
  }
  await page.mouse.move(from.x + from.width / 2, from.y + from.height / 2);
  await page.mouse.down();
  await page.mouse.move(to.x + to.width / 2, to.y + to.height / 2, { steps: 10 });
  await page.mouse.up();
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

test('creates a project, drags a panel onto the roof, changes the house and deletes it', async ({
  page,
}) => {
  const name = `E2E ${Date.now()}`;
  await page.goto('/projekte');

  await page.getByLabel('Name', { exact: true }).fill(name);
  await page.getByLabel('Haus').selectOption({ label: 'Satteldachhaus' });
  await page.getByRole('button', { name: 'Anlegen' }).click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  await expect(page).toHaveURL(/\/projekte\/e2e-\d+$/);

  await page.getByRole('radio', { name: /^Dach Nord/ }).check();
  const roof = page.getByRole('group', { name: /^Dachfläche Dach Nord/ });
  await drag(page, page.getByRole('button', { name: /^XXL 600/ }), roof);
  await expect(roof.getByRole('button', { name: 'Modul 1: XXL 600', exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.getByRole('status')).toHaveText(`„${name}“ wurde gespeichert.`);

  await page.reload();
  await expect(page.getByRole('radio', { name: 'Dach Nord 1 Modul' })).toBeVisible();
  await page.getByRole('radio', { name: /^Dach Nord/ }).check();
  await expect(roof.getByRole('button', { name: 'Modul 1: XXL 600', exact: true })).toBeVisible();

  await page.getByRole('combobox', { name: /^Haus/ }).selectOption({ label: 'Walmdachhaus' });
  await expect(
    page.getByText('Beim Wechsel zu „Walmdachhaus“ werden das Modul entfernt.'),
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
