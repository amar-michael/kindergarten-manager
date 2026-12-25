import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ChargePreview,
  ChildDetails,
  ChildSummary,
  CreateChildRequest,
  CalendarDayInfo,
  DayHoursInfo,
  MonthStaffInfo,
  FamilySummary,
  KindergartenLatePickupOptions,
  KindergartenSummary,
  LatePickupOptionInfo,
  RecordLatePickupRequest,
  FormTemplateInfo,
  PublicFormInfo,
  FormDetails,
  FormInfo,
  InquiryInfo,
  KindergartenContractDetails,
  SaveInquiryRequest,
  SendFormResult,
  SignFormRequest,
  RegistrationsOverview,
  RenewChild,
  RenewalsInfo,
  SaveLatePickupOptionRequest,
  SchoolYearInfo,
  SettingItem,
  UpdateChildRequest,
  OperatorInfo,
  SaveOperatorRequest,
  CalendarInfo,
  SaveCalendarEventRequest,
  CalendarRecipients,
  ApproveCalendarResult,
  StaffInfo,
} from './api.models';

/**
 * All calls to the server go through here. The paths start with /api, which
 * the development server forwards to the C# API (see proxy.conf.json).
 */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  getKindergartens(): Observable<KindergartenSummary[]> {
    return this.http.get<KindergartenSummary[]>('/api/kindergartens');
  }

  updateKindergartenColor(kindergartenId: number, themeColor: string | null): Observable<void> {
    return this.http.put<void>(`/api/kindergartens/${kindergartenId}/theme-color`, { themeColor });
  }

  getChildren(kindergartenId: number, includeLeft = false): Observable<ChildSummary[]> {
    const params = new HttpParams().set('includeLeft', includeLeft);
    return this.http.get<ChildSummary[]>(`/api/kindergartens/${kindergartenId}/children`, { params });
  }

  getFamilies(): Observable<FamilySummary[]> {
    return this.http.get<FamilySummary[]>('/api/families');
  }

  getChild(id: number): Observable<ChildDetails> {
    return this.http.get<ChildDetails>(`/api/children/${id}`);
  }

  createChild(request: CreateChildRequest): Observable<ChildDetails> {
    return this.http.post<ChildDetails>('/api/children', request);
  }

  updateChild(id: number, request: UpdateChildRequest): Observable<ChildDetails> {
    return this.http.put<ChildDetails>(`/api/children/${id}`, request);
  }

  /** @param fromMonth "yyyy-MM", as an <input type="month"> gives it. */
  startExtendedDay(childId: number, fromMonth: string, latePickupOptionId: number): Observable<ChildDetails> {
    return this.http.post<ChildDetails>(`/api/children/${childId}/extended-day`, {
      fromMonth: `${fromMonth}-01`,
      latePickupOptionId,
    });
  }

  /** @param lastMonth "yyyy-MM": the last month that is still charged. */
  stopExtendedDay(childId: number, lastMonth: string): Observable<ChildDetails> {
    return this.http.post<ChildDetails>(`/api/children/${childId}/extended-day/stop`, { lastMonth: `${lastMonth}-01` });
  }

  recordLatePickup(childId: number, request: RecordLatePickupRequest): Observable<ChildDetails> {
    return this.http.post<ChildDetails>(`/api/children/${childId}/late-pickups`, request);
  }

  deleteLatePickup(childId: number, latePickupId: number): Observable<ChildDetails> {
    return this.http.delete<ChildDetails>(`/api/children/${childId}/late-pickups/${latePickupId}`);
  }

  // ---- School years and renewal ----

  getSchoolYears(): Observable<SchoolYearInfo[]> {
    return this.http.get<SchoolYearInfo[]>('/api/school-years');
  }

  /** Opens the next school year as a copy of the latest one. */
  openNextSchoolYear(): Observable<SchoolYearInfo> {
    return this.http.post<SchoolYearInfo>('/api/school-years', {});
  }

  getRenewals(kindergartenId: number, schoolYearId: number): Observable<RenewalsInfo> {
    const params = new HttpParams().set('schoolYearId', schoolYearId);
    return this.http.get<RenewalsInfo>(`/api/kindergartens/${kindergartenId}/renewals`, { params });
  }

  renew(kindergartenId: number, schoolYearId: number, children: RenewChild[]): Observable<RenewalsInfo> {
    return this.http.post<RenewalsInfo>(`/api/kindergartens/${kindergartenId}/renewals`, { schoolYearId, children });
  }

  /** The child does not continue to the year: the last day becomes 31 August. */
  markNotContinuing(kindergartenId: number, schoolYearId: number, childId: number): Observable<RenewalsInfo> {
    const params = new HttpParams().set('schoolYearId', schoolYearId);
    return this.http.post<RenewalsInfo>(`/api/kindergartens/${kindergartenId}/renewals/${childId}/leave`, {}, { params });
  }

  /** Makes a kindergarten active (or not) in a school year. */
  setKindergartenActive(schoolYearId: number, kindergartenId: number, active: boolean): Observable<void> {
    return this.http.put<void>(`/api/school-years/${schoolYearId}/kindergartens/${kindergartenId}`, { active });
  }

  // ---- Registration: places, deposits and the waiting list ----

  getRegistrations(kindergartenId: number, schoolYearId: number): Observable<RegistrationsOverview> {
    const params = new HttpParams().set('schoolYearId', schoolYearId);
    return this.http.get<RegistrationsOverview>(`/api/kindergartens/${kindergartenId}/registrations`, { params });
  }

  /** @param paidDate "yyyy-MM-dd"; default today. */
  markDepositPaid(registrationId: number, paidDate?: string): Observable<RegistrationsOverview> {
    return this.http.post<RegistrationsOverview>(`/api/registrations/${registrationId}/deposit-paid`, { paidDate: paidDate || null });
  }

  extendDueDate(registrationId: number, dueDate: string): Observable<RegistrationsOverview> {
    return this.http.post<RegistrationsOverview>(`/api/registrations/${registrationId}/due-date`, { dueDate });
  }

  cancelRegistration(registrationId: number): Observable<RegistrationsOverview> {
    return this.http.post<RegistrationsOverview>(`/api/registrations/${registrationId}/cancel`, {});
  }

  moveInWaitlist(registrationId: number, up: boolean): Observable<RegistrationsOverview> {
    return this.http.post<RegistrationsOverview>(`/api/registrations/${registrationId}/move`, { up });
  }

  /** Gives a child from the waiting list a free place; the child then waits for the deposit. */
  offerPlace(registrationId: number): Observable<RegistrationsOverview> {
    return this.http.post<RegistrationsOverview>(`/api/registrations/${registrationId}/offer-place`, {});
  }

  // ---- The registration form (the contract with the parents) ----

  getFormTemplate(schoolYearId: number, kindergartenId: number | null): Observable<FormTemplateInfo> {
    let params = new HttpParams().set('schoolYearId', schoolYearId);
    if (kindergartenId !== null) {
      params = params.set('kindergartenId', kindergartenId);
    }
    return this.http.get<FormTemplateInfo>('/api/form-templates', { params });
  }

  saveFormTemplate(schoolYearId: number, kindergartenId: number | null, title: string, body: string): Observable<FormTemplateInfo> {
    return this.http.put<FormTemplateInfo>('/api/form-templates', { schoolYearId, kindergartenId, title, body });
  }

  /** The kindergarten uses the general form of the year again. */
  deleteOwnFormTemplate(schoolYearId: number, kindergartenId: number): Observable<FormTemplateInfo> {
    const params = new HttpParams().set('schoolYearId', schoolYearId).set('kindergartenId', kindergartenId);
    return this.http.delete<FormTemplateInfo>('/api/form-templates', { params });
  }

  getForm(formId: number): Observable<FormInfo> {
    return this.http.get<FormInfo>(`/api/forms/${formId}`);
  }

  /** The form of a child's registration for a year (404 if none was made yet). */
  getRegistrationForm(registrationId: number): Observable<FormInfo> {
    return this.http.get<FormInfo>(`/api/registrations/${registrationId}/form`);
  }

  /** Makes the registration's form (if needed) and sends it. @param email default: the parents' email. */
  sendRegistrationForm(registrationId: number, email?: string): Observable<SendFormResult> {
    return this.http.post<SendFormResult>(`/api/registrations/${registrationId}/form/send`, { email: email || null });
  }

  /** Sends a form again: a new link; the old one stops working. */
  resendForm(formId: number, email?: string): Observable<SendFormResult> {
    return this.http.post<SendFormResult>(`/api/forms/${formId}/send`, { email: email || null });
  }

  uploadSignedForm(formId: number, file: File): Observable<FormInfo> {
    const body = new FormData();
    body.append('file', file);
    return this.http.post<FormInfo>(`/api/forms/${formId}/upload`, body);
  }

  signedFormFileUrl(formId: number): string {
    return `/api/forms/${formId}/file`;
  }

  /** The manager approves the details: for an inquiry this creates the family, the child and the registration. */
  applyFormDetails(formId: number, details: FormDetails, startDate?: string): Observable<FormInfo> {
    return this.http.post<FormInfo>(`/api/forms/${formId}/apply`, { details, startDate: startDate || null });
  }

  /** Fills an unsigned form again with what is up to date. */
  refreshForm(formId: number): Observable<FormInfo> {
    return this.http.post<FormInfo>(`/api/forms/${formId}/refresh`, {});
  }

  setPersonalTerms(formId: number, personalTerms: string): Observable<FormInfo> {
    return this.http.put<FormInfo>(`/api/forms/${formId}/personal-terms`, { personalTerms });
  }

  /** A corrected form for a signed one, sent to the parents to sign again. */
  amendForm(formId: number, personalTerms: string | null, email?: string): Observable<SendFormResult> {
    return this.http.post<SendFormResult>(`/api/forms/${formId}/amend`, { personalTerms, email: email || null });
  }

  /** The form as a PDF: as saved (and signed), or filled again with today's details. A link, to download. */
  formPdfUrl(formId: number, current = false): string {
    return `/api/forms/${formId}/pdf${current ? '?current=true' : ''}`;
  }

  getStaff(schoolYearId: number, kindergartenId: number): Observable<StaffInfo> {
    return this.http.get<StaffInfo>('/api/staff', { params: { schoolYearId, kindergartenId } });
  }

  addStaff(schoolYearId: number, kindergartenId: number, employeeId: number | null, share: number): Observable<StaffInfo> {
    return this.http.post<StaffInfo>('/api/staff', { employeeId, share }, { params: { schoolYearId, kindergartenId } });
  }

  updateStaff(id: number, share: number): Observable<StaffInfo> {
    return this.http.put<StaffInfo>(`/api/staff/${id}`, { share });
  }

  removeStaff(id: number): Observable<StaffInfo> {
    return this.http.delete<StaffInfo>(`/api/staff/${id}`);
  }

  getOperator(): Observable<OperatorInfo> {
    return this.http.get<OperatorInfo>('/api/operator');
  }

  saveOperator(request: SaveOperatorRequest): Observable<OperatorInfo> {
    return this.http.put<OperatorInfo>('/api/operator', request);
  }

  private calendarParams(schoolYearId: number, kindergartenId: number | null): HttpParams {
    let params = new HttpParams().set('schoolYearId', schoolYearId);
    return kindergartenId === null ? params : params.set('kindergartenId', kindergartenId);
  }

  getCalendar(schoolYearId: number, kindergartenId: number | null): Observable<CalendarInfo> {
    return this.http.get<CalendarInfo>('/api/calendars', { params: this.calendarParams(schoolYearId, kindergartenId) });
  }

  addCalendarEvent(schoolYearId: number, kindergartenId: number | null, request: SaveCalendarEventRequest): Observable<CalendarInfo> {
    return this.http.post<CalendarInfo>('/api/calendars/events', request, { params: this.calendarParams(schoolYearId, kindergartenId) });
  }

  updateCalendarEvent(id: number, request: SaveCalendarEventRequest): Observable<CalendarInfo> {
    return this.http.put<CalendarInfo>(`/api/calendars/events/${id}`, request);
  }

  deleteCalendarEvent(id: number): Observable<CalendarInfo> {
    return this.http.delete<CalendarInfo>(`/api/calendars/events/${id}`);
  }

  makeOwnCalendar(schoolYearId: number, kindergartenId: number): Observable<CalendarInfo> {
    return this.http.post<CalendarInfo>('/api/calendars/own', null, { params: this.calendarParams(schoolYearId, kindergartenId) });
  }

  deleteOwnCalendar(schoolYearId: number, kindergartenId: number): Observable<CalendarInfo> {
    return this.http.delete<CalendarInfo>('/api/calendars/own', { params: this.calendarParams(schoolYearId, kindergartenId) });
  }

  /** The staff of a kindergarten in a month (yyyy-mm-01), and the children and staff they need. */
  getMonthStaff(schoolYearId: number, kindergartenId: number, month: string): Observable<MonthStaffInfo> {
    return this.http.get<MonthStaffInfo>('/api/staff/month', { params: { schoolYearId, kindergartenId, month } });
  }

  /** Phone and email of an employee, or of the operator (employeeId null). */
  saveStaffContact(employeeId: number | null, phone: string, email: string): Observable<void> {
    return this.http.put<void>('/api/staff/contact', { employeeId, phone: phone.trim() || null, email: email.trim() || null });
  }

  /** Hebrew dates and holidays from one date to another (yyyy-mm-dd). */
  getCalendarDays(from: string, to: string): Observable<CalendarDayInfo[]> {
    return this.http.get<CalendarDayInfo[]>('/api/calendars/days', { params: { from, to } });
  }

  calendarPdfUrl(schoolYearId: number, kindergartenId: number | null): string {
    return `/api/calendars/pdf?${this.calendarParams(schoolYearId, kindergartenId).toString()}`;
  }

  getCalendarRecipients(schoolYearId: number, kindergartenId: number | null): Observable<CalendarRecipients> {
    return this.http.get<CalendarRecipients>('/api/calendars/recipients', { params: this.calendarParams(schoolYearId, kindergartenId) });
  }

  approveCalendar(schoolYearId: number, kindergartenId: number | null): Observable<ApproveCalendarResult> {
    return this.http.post<ApproveCalendarResult>('/api/calendars/approve', null, { params: this.calendarParams(schoolYearId, kindergartenId) });
  }

  getContractDetails(kindergartenId: number): Observable<KindergartenContractDetails> {
    return this.http.get<KindergartenContractDetails>(`/api/kindergartens/${kindergartenId}/contract-details`);
  }

  saveContractDetails(kindergartenId: number, details: KindergartenContractDetails): Observable<KindergartenContractDetails> {
    return this.http.put<KindergartenContractDetails>(`/api/kindergartens/${kindergartenId}/contract-details`, details);
  }

  // ---- Inquiries ----

  getInquiries(includeClosed = false): Observable<InquiryInfo[]> {
    return this.http.get<InquiryInfo[]>('/api/inquiries', { params: new HttpParams().set('includeClosed', includeClosed) });
  }

  getInquiry(id: number): Observable<InquiryInfo> {
    return this.http.get<InquiryInfo>(`/api/inquiries/${id}`);
  }

  createInquiry(request: SaveInquiryRequest): Observable<InquiryInfo> {
    return this.http.post<InquiryInfo>('/api/inquiries', request);
  }

  updateInquiry(id: number, request: SaveInquiryRequest): Observable<InquiryInfo> {
    return this.http.put<InquiryInfo>(`/api/inquiries/${id}`, request);
  }

  /** @param visitAt local time "yyyy-MM-ddTHH:mm". */
  scheduleVisit(id: number, visitAt: string): Observable<InquiryInfo> {
    return this.http.post<InquiryInfo>(`/api/inquiries/${id}/visit`, { visitAt });
  }

  markVisited(id: number): Observable<InquiryInfo> {
    return this.http.post<InquiryInfo>(`/api/inquiries/${id}/visited`, {});
  }

  markNotRelevant(id: number): Observable<InquiryInfo> {
    return this.http.post<InquiryInfo>(`/api/inquiries/${id}/not-relevant`, {});
  }

  reopenInquiry(id: number): Observable<InquiryInfo> {
    return this.http.post<InquiryInfo>(`/api/inquiries/${id}/reopen`, {});
  }

  sendInquiryForm(id: number, email?: string): Observable<SendFormResult> {
    return this.http.post<SendFormResult>(`/api/inquiries/${id}/form/send`, { email: email || null });
  }

  getPublicForm(token: string): Observable<PublicFormInfo> {
    return this.http.get<PublicFormInfo>(`/api/public/sign/${encodeURIComponent(token)}`);
  }

  submitPublicDetails(token: string, details: FormDetails): Observable<PublicFormInfo> {
    return this.http.post<PublicFormInfo>(`/api/public/sign/${encodeURIComponent(token)}/details`, details);
  }

  signPublicForm(token: string, request: SignFormRequest): Observable<PublicFormInfo> {
    return this.http.post<PublicFormInfo>(`/api/public/sign/${encodeURIComponent(token)}`, request);
  }

  // ---- Kindergarten hours and late pickup tiers (by school year) ----

  getHours(kindergartenId: number, schoolYearId: number): Observable<DayHoursInfo[]> {
    const params = new HttpParams().set('schoolYearId', schoolYearId);
    return this.http.get<DayHoursInfo[]>(`/api/kindergartens/${kindergartenId}/hours`, { params });
  }

  saveHours(kindergartenId: number, schoolYearId: number, days: DayHoursInfo[]): Observable<void> {
    const params = new HttpParams().set('schoolYearId', schoolYearId);
    return this.http.put<void>(`/api/kindergartens/${kindergartenId}/hours`, days, { params });
  }

  /**
   * The tiers parents can choose in a kindergarten (its own, or the defaults), in the
   * school year of the date ("yyyy-MM-dd"; default today).
   */
  getKindergartenLatePickupOptions(kindergartenId: number, date?: string): Observable<KindergartenLatePickupOptions> {
    const params = date ? new HttpParams().set('date', date) : new HttpParams();
    return this.http.get<KindergartenLatePickupOptions>(`/api/kindergartens/${kindergartenId}/late-pickup-options`, { params });
  }

  /** The tiers of one scope exactly, in a year: a kindergarten's own, or the defaults (null). */
  getLatePickupOptions(schoolYearId: number, kindergartenId: number | null): Observable<LatePickupOptionInfo[]> {
    let params = new HttpParams().set('schoolYearId', schoolYearId);
    if (kindergartenId !== null) {
      params = params.set('kindergartenId', kindergartenId);
    }
    return this.http.get<LatePickupOptionInfo[]>('/api/late-pickup-options', { params });
  }

  createLatePickupOption(request: SaveLatePickupOptionRequest): Observable<LatePickupOptionInfo> {
    return this.http.post<LatePickupOptionInfo>('/api/late-pickup-options', request);
  }

  updateLatePickupOption(id: number, request: SaveLatePickupOptionRequest): Observable<LatePickupOptionInfo> {
    return this.http.put<LatePickupOptionInfo>(`/api/late-pickup-options/${id}`, request);
  }

  deleteLatePickupOption(id: number): Observable<void> {
    return this.http.delete<void>(`/api/late-pickup-options/${id}`);
  }

  // ---- Settings ----

  getSettings(schoolYearId: number, kindergartenId: number | null): Observable<SettingItem[]> {
    let params = new HttpParams().set('schoolYearId', schoolYearId);
    if (kindergartenId !== null) {
      params = params.set('kindergartenId', kindergartenId);
    }
    return this.http.get<SettingItem[]>('/api/settings', { params });
  }

  /** value null removes a kindergarten's own value, so the general one applies. */
  saveSetting(key: string, schoolYearId: number, kindergartenId: number | null, value: number | null): Observable<void> {
    return this.http.put<void>(`/api/settings/${key}`, { schoolYearId, kindergartenId, value });
  }

  /** @param month "yyyy-MM", as an <input type="month"> gives it. */
  getChargePreview(childId: number, month: string, campDays = 0): Observable<ChargePreview> {
    const params = new HttpParams().set('month', `${month}-01`).set('campDays', campDays);
    return this.http.get<ChargePreview>(`/api/children/${childId}/charge-preview`, { params });
  }
}
