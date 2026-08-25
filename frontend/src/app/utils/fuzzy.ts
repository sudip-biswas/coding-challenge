/**
 * Fuzzy subsequence matching, small enough not to need a dependency.
 *
 * Every character of the query must appear in the text in order, but not
 * necessarily together — so "acst" finds "Acoustic Night". The score rewards
 * matches that land on word starts and run together, which is what makes
 * "meet greet" rank above an incidental scatter of the same letters.
 *
 * Returns null when the query does not match at all.
 */
export function fuzzyScore(query: string, text: string): number | null {
  const needle = query.trim().toLowerCase();
  if (needle.length === 0) {
    return 0;
  }

  const haystack = text.toLowerCase();
  let score = 0;
  let cursor = 0;
  let streak = 0;

  for (const char of needle) {
    // Spaces in the query are separators, not characters to find.
    if (char === ' ') {
      streak = 0;
      continue;
    }

    const index = haystack.indexOf(char, cursor);
    if (index === -1) {
      return null;
    }

    const isWordStart = index === 0 || /[\s\-–—·:,.'"()]/.test(haystack[index - 1]);
    score += isWordStart ? 8 : 2;

    if (index === cursor) {
      streak += 3;
      score += streak;
    } else {
      streak = 0;
      score -= Math.min(index - cursor, 6);
    }

    cursor = index + 1;
  }

  return score;
}
