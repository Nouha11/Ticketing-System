import { TestBed, ComponentFixture } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { of, throwError } from 'rxjs';
import { TicketDetailComponent } from './ticket-detail';
import { TicketService } from '../../services/ticket.service';
import { Ticket } from '../../models/ticket.model';
import { provideRouter } from '@angular/router';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';

describe('TicketDetailComponent', () => {
  let fixture: ComponentFixture<TicketDetailComponent>;
  let component: TicketDetailComponent;
  let ticketServiceSpy: { getById: ReturnType<typeof vi.fn> };

  const baseTicket: Ticket = {
    id: 1,
    title: 'VPN issue',
    description: 'Cannot connect',
    status: 'Open',
    priority: 'High',
    category: 'Network',
    createdAt: '2026-08-10T09:00:00Z',
  };

  async function setupComponent(ticket: Ticket, routeId = '1') {
    ticketServiceSpy = { getById: vi.fn().mockReturnValue(of(ticket)) };

    await TestBed.configureTestingModule({
      imports: [TicketDetailComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: TicketService, useValue: ticketServiceSpy },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: { get: () => routeId } } },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(TicketDetailComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  afterEach(() => TestBed.resetTestingModule());

  it('renders ticket title', async () => {
    await setupComponent(baseTicket);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('VPN issue');
  });

  it('renders non-null aiCategory', async () => {
    await setupComponent({ ...baseTicket, aiCategory: 'Software' });
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Software');
  });

  it('renders "—" when aiCategory is null', async () => {
    await setupComponent({ ...baseTicket, aiCategory: null });
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('—');
  });

  it('renders "—" when aiPriority is null', async () => {
    await setupComponent({ ...baseTicket, aiPriority: null });
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('—');
  });

  it('renders non-null aiPriority', async () => {
    await setupComponent({ ...baseTicket, aiPriority: 'Critical' });
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Critical');
  });

  it('renders "AI analysis unavailable" when aiSuggestedSolution is null', async () => {
    await setupComponent({ ...baseTicket, aiSuggestedSolution: null });
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('AI analysis unavailable');
  });

  it('renders "AI analysis unavailable" when aiSuggestedSolution is empty string', async () => {
    await setupComponent({ ...baseTicket, aiSuggestedSolution: '' });
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('AI analysis unavailable');
  });

  it('renders aiSuggestedSolution when present', async () => {
    await setupComponent({ ...baseTicket, aiSuggestedSolution: 'Restart the VPN client' });
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Restart the VPN client');
  });

  it('calls ticketService.getById with the route id', async () => {
    await setupComponent(baseTicket, '42');
    expect(ticketServiceSpy.getById).toHaveBeenCalledWith(42);
  });

  it('shows error message when API call fails', async () => {
    const errorSpy = { getById: vi.fn().mockReturnValue(throwError(() => new Error('not found'))) };

    await TestBed.configureTestingModule({
      imports: [TicketDetailComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: TicketService, useValue: errorSpy },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: { get: () => '1' } } },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(TicketDetailComponent);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Could not load ticket.');
  });
});
