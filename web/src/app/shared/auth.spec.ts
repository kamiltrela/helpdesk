import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { authGuard, staffGuard } from './auth';

// Regression test: guards used to call inject() after an await, which throws NG0203
// for signed-out visitors.
describe('route guards', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  function run(guard: typeof authGuard) {
    return TestBed.runInInjectionContext(() => guard({} as never, {} as never)) as Promise<boolean | UrlTree>;
  }

  it('sends signed-out visitors to /login', async () => {
    const result = run(authGuard);
    http.expectOne('/api/auth/me').flush(null, { status: 401, statusText: 'Unauthorized' });
    const tree = (await result) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(tree)).toBe('/login');
  });

  it('sends requesters away from staff pages', async () => {
    const result = run(staffGuard);
    http.expectOne('/api/auth/me').flush({ id: 1, name: 'R', email: 'r@x', role: 'Requester', isDemo: true });
    const tree = (await result) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(tree)).toBe('/tickets');
  });
});
