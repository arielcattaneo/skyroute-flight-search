import axe from 'axe-core';

/** Test timeout for a test that runs axe, which needs a few seconds in jsdom. */
export const AXE_TIMEOUT = 30_000;

/**
 * Runs the axe accessibility rules on a rendered element and describes each
 * violation in one line, so a failing test says what is wrong and where.
 * Use it as `expect(await axeViolations(element)).toEqual([])`, with
 * `AXE_TIMEOUT` as the test timeout.
 *
 * Two rules are off, each because jsdom or a fragment cannot answer it:
 * - `color-contrast`: jsdom does no layout or painting, so contrast cannot be
 *   measured here. It is checked in a real browser instead.
 * - `region`: it asks that all page content sit in landmarks, which only the
 *   whole page can satisfy. The app shell provides the landmarks.
 */
export async function axeViolations(element: Element): Promise<string[]> {
  const results = await axe.run(element, {
    // Only violations are reported, which spares axe most of its work.
    resultTypes: ['violations'],
    rules: {
      'color-contrast': { enabled: false },
      region: { enabled: false },
    },
  });

  return results.violations.flatMap((violation) =>
    violation.nodes.map((node) => `${violation.id}: ${violation.help} (${node.target.join(' ')})`),
  );
}
