import { fuzzyScore } from './fuzzy';

describe('fuzzyScore', () => {

  it('scores an empty query as neutral', () => {
    expect(fuzzyScore('', 'Acoustic Night')).toBe(0);
    expect(fuzzyScore('   ', 'Acoustic Night')).toBe(0);
  });

  it('matches an exact substring', () => {
    expect(fuzzyScore('acoustic', 'Acoustic Night at The Venue')).not.toBeNull();
  });

  it('ignores case', () => {
    expect(fuzzyScore('ACOUSTIC', 'Acoustic Night')).toEqual(fuzzyScore('acoustic', 'Acoustic Night'));
  });

  it('matches characters spread through the text', () => {
    // The point of fuzzy: 'acst' is a subsequence of 'ACouSTic'.
    expect(fuzzyScore('acst', 'Acoustic Night')).not.toBeNull();
  });

  it('returns null when a character is missing', () => {
    expect(fuzzyScore('zzz', 'Acoustic Night')).toBeNull();
  });

  it('returns null when characters appear out of order', () => {
    expect(fuzzyScore('thgin', 'Acoustic Night')).toBeNull();
  });

  it('treats spaces in the query as separators', () => {
    expect(fuzzyScore('meet greet', 'Meet & Greet — VIP Experience')).not.toBeNull();
  });

  it('ranks a word-start match above a mid-word one', () => {
    const wordStart = fuzzyScore('vip', 'Meet & Greet — VIP Experience')!;
    const midWord = fuzzyScore('vip', 'Savi Piano')!;

    expect(wordStart).toBeGreaterThan(midWord);
  });

  it('ranks a consecutive run above a scattered match', () => {
    const consecutive = fuzzyScore('sound', 'Summer Soundwave Festival')!;
    const scattered = fuzzyScore('sound', 'xsxxoxxuxxnxxd')!;

    expect(scattered).not.toBeNull();
    expect(consecutive).toBeGreaterThan(scattered);
  });

  it('ranks the better of two real events higher', () => {
    const acoustic = fuzzyScore('acoustic', 'Acoustic Night at The Venue')!;
    const other = fuzzyScore('acoustic', 'Summer Soundwave Festival');

    expect(other).toBeNull();
    expect(acoustic).toBeGreaterThan(0);
  });
});
