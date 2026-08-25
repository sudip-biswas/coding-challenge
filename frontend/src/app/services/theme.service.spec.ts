import { TestBed } from '@angular/core/testing';
import { ThemeService } from './theme.service';

const KEY = 'fanevents.theme.v1';

let systemPrefersDark = false;

/** Pretends the operating system is set one way or the other. */
function fakeSystemPreference(prefersDark: boolean): void {
  systemPrefersDark = prefersDark;
}

function create(): ThemeService {
  TestBed.configureTestingModule({});
  return TestBed.inject(ThemeService);
}

describe('ThemeService', () => {

  beforeEach(() => {
    localStorage.removeItem(KEY);
    document.documentElement.removeAttribute('data-theme');
    TestBed.resetTestingModule();

    // One spy for the whole spec, reading a value each test can change — the
    // service is constructed more than once per test to simulate reloads.
    systemPrefersDark = false;
    spyOn(window, 'matchMedia').and.callFake(() => ({
      get matches() { return systemPrefersDark; },
      media: '(prefers-color-scheme: dark)',
      addEventListener: () => {},
      removeEventListener: () => {},
      addListener: () => {},
      removeListener: () => {},
      onchange: null,
      dispatchEvent: () => false
    } as unknown as MediaQueryList));
  });

  afterEach(() => {
    localStorage.removeItem(KEY);
    document.documentElement.removeAttribute('data-theme');
  });

  it('follows a light system by default', () => {
    fakeSystemPreference(false);

    expect(create().theme()).toBe('light');
  });

  it('follows a dark system by default', () => {
    fakeSystemPreference(true);

    expect(create().theme()).toBe('dark');
  });

  it('sets no attribute while following the system', () => {
    fakeSystemPreference(true);
    create();

    // Without the attribute the media query stays in charge, so a system
    // switch is picked up without a reload.
    expect(document.documentElement.hasAttribute('data-theme')).toBeFalse();
  });

  it('toggles to the opposite of what is showing', () => {
    fakeSystemPreference(false);
    const service = create();

    service.toggle();

    expect(service.theme()).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
  });

  it('toggles back again', () => {
    fakeSystemPreference(false);
    const service = create();

    service.toggle();
    service.toggle();

    expect(service.theme()).toBe('light');
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
  });

  it('remembers the choice across a reload', () => {
    fakeSystemPreference(false);
    create().toggle();

    TestBed.resetTestingModule();
    fakeSystemPreference(false);

    expect(create().theme()).toBe('dark');
  });

  it('lets an explicit choice win over the system', () => {
    localStorage.setItem(KEY, 'light');
    fakeSystemPreference(true);

    expect(create().theme()).toBe('light');
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
  });

  it('ignores a stored value it does not understand', () => {
    localStorage.setItem(KEY, 'neon');
    fakeSystemPreference(true);

    expect(create().theme()).toBe('dark');
    expect(document.documentElement.hasAttribute('data-theme')).toBeFalse();
  });
});
