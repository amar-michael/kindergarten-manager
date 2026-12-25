// The shapes of the JSON the API returns. They mirror the C# records in
// src/KindergartenManager.Api/Contracts. Dates arrive as "yyyy-MM-dd" strings.

export interface KindergartenSummary {
  id: number;
  name: string;
  address: string | null;
  activeChildren: number;
  /** "#RRGGBB", or null for the default gold. */
  themeColor: string | null;
  /** The school years in which the kindergarten is active. */
  schoolYearIds: number[];
}

export interface FamilySummary {
  id: number;
  familyName: string;
}

export interface ChildSummary {
  id: number;
  firstName: string;
  lastName: string;
  familyName: string;
  startDate: string;
  endDate: string | null;
  /** The child's late pickup tier this month ("חצי שעה"), or null. */
  latePickupNow: string | null;
  /** Enrolled in this school year, but the renewal was not approved yet. */
  needsRenewal: boolean;
  /** The registration for this school year (or the child's first year, if later). */
  status: RegistrationStatus | null;
}

/** Where a child stands for a school year. Only Registered is charged. */
export type RegistrationStatus = 'Waitlist' | 'Pending' | 'Registered' | 'Cancelled';

export const REGISTRATION_STATUS_TEXT: Record<RegistrationStatus, string> = {
  Waitlist: 'ברשימת המתנה',
  Pending: 'ממתין להשלמת רישום',
  Registered: 'רשום',
  Cancelled: 'בוטל',
};

/** Places in a kindergarten in a school year. taken: the most children holding a place on one day. */
export interface PlacesInfo {
  capacity: number;
  taken: number;
  free: number;
}

export interface RegistrationRow {
  id: number;
  childId: number;
  firstName: string;
  lastName: string;
  familyName: string;
  startDate: string;
  endDate: string | null;
  status: RegistrationStatus;
  depositAmount: number;
  depositDueDate: string | null;
  depositPaidDate: string | null;
  /** The due date passed: the place is no longer held. */
  depositOverdue: boolean;
  waitlistOrder: number | null;
  monthlyPrice: number;
  formId: number | null;
  formState: FormState;
  formSentAt: string | null;
  formSignedAt: string | null;
  /** The parents filled in details that the manager did not approve yet. */
  formNeedsReview: boolean;
  /** The form text is no longer up to date. */
  formOutdated: boolean;
}

/** The registration form (the contract): not sent yet, sent for signing, or signed. */
export type FormState = 'NotSent' | 'Sent' | 'Filled' | 'Signed';

export const FORM_STATE_TEXT: Record<FormState, string> = {
  NotSent: 'עוד לא נשלח',
  Sent: 'נשלח, ממתין להורים',
  Filled: 'ההורים מילאו, עוד לא חתמו',
  Signed: 'נחתם',
};

export interface FormTemplateInfo {
  schoolYearId: number;
  kindergartenId: number | null;
  title: string;
  body: string;
  /** For a kindergarten: it has its own form (otherwise the general form is shown). */
  isOwn: boolean;
  fields: string[];
}

/** The details the parents fill in the registration form. */
export interface FormChild {
  firstName: string;
  lastName: string;
  /** An ID number already in the system comes hidden, like "•••••0174"; sent back as is, it is kept. */
  nationalId: string | null;
  birthDate: string | null;
  /** Health, allergies and anything the staff should know. */
  notes: string | null;
  healthFund?: string | null;
  /** Consent to photos sent to the kindergarten's parents. Null = not answered. */
  photoConsent?: boolean | null;
}

/** Someone other than the parents who may pick the child up. */
export interface FormPickup {
  name: string;
  relation: string | null;
  phone: string;
}

export interface FormParent {
  firstName: string;
  lastName: string;
  nationalId: string | null;
  phone: string | null;
  email: string | null;
}

/** The child and one or two parents (the first is the main contact). */
export interface FormDetails {
  child: FormChild;
  parents: FormParent[];
  address?: string | null;
  pickups?: FormPickup[];
}

/** A registration form, for the manager. */
export interface FormInfo {
  id: number;
  registrationId: number | null;
  inquiryId: number | null;
  childId: number | null;
  /** The child's name, or for an inquiry the parent's name. */
  name: string;
  kindergartenName: string;
  kindergartenColor: string | null;
  schoolYearName: string;
  state: FormState;
  title: string | null;
  content: string | null;
  sentAt: string | null;
  sentTo: string | null;
  linkExpiresAt: string | null;
  signMethod: 'Digital' | 'Upload' | 'Paper' | null;
  signedAt: string | null;
  signerName: string | null;
  signerNationalId: string | null;
  signatureImage: string | null;
  signerIp: string | null;
  contentIntact: boolean | null;
  fileName: string | null;
  /** What the parents filled in (null until they do). */
  details: FormDetails | null;
  detailsSubmittedAt: string | null;
  detailsAppliedAt: string | null;
  /** For a registration: the details in the system now, to compare. */
  current: FormDetails | null;
  /** The parents filled in details that the manager did not approve yet. */
  needsReview: boolean;
  suggestedEmail: string | null;
  desiredStartDate: string | null;
  yearFirstDay: string;
  yearLastDay: string;
  /** Terms for this child only, such as an agreed discount. */
  personalTerms: string | null;
  /** The text is no longer what it would be today (prices, discount, terms or the form changed). */
  outdated: boolean;
  /** The lines of the up-to-date text that differ. */
  changedLines: string[];
  /** This form was replaced by a corrected one. */
  replacedAt: string | null;
  replacedByFormId: number | null;
  /** Earlier versions this form replaced, newest first. */
  history: { id: number; signedAt: string | null; signMethod: string | null; replacedAt: string | null }[];
  operatorName: string | null;
  operatorSignature: string | null;
}

export interface SendFormResult {
  link: string;
  sentTo: string;
  expiresAt: string;
  /** In development the email is only saved in a folder. */
  savedOnly: boolean;
  form: FormInfo;
}

/** What a parent sees through the personal link. */
export interface PublicFormInfo {
  title: string;
  /** The form filled with the details; null until the details are filled in. */
  content: string | null;
  kindergartenName: string;
  kindergartenColor: string | null;
  schoolYearName: string;
  details: FormDetails;
  detailsSubmitted: boolean;
  signed: boolean;
  signedAt: string | null;
  /** Sent back when signing: if the form was updated since, the parent reads it again. */
  contentHash: string | null;
  /** A corrected form, replacing one the parents signed. */
  amended: boolean;
  operatorName: string | null;
  /** The operator's signature (PNG data URL), shown under the contract. */
  operatorSignature: string | null;
}

export type InquiryStatus = 'New' | 'VisitScheduled' | 'Visited' | 'FormSent' | 'FormReturned' | 'Converted' | 'NotRelevant';

export const INQUIRY_STATUS_TEXT: Record<InquiryStatus, string> = {
  New: 'חדשה',
  VisitScheduled: 'נקבע ביקור',
  Visited: 'ביקרו',
  FormSent: 'נשלח טופס',
  FormReturned: 'הטופס חזר',
  Converted: 'נרשם',
  NotRelevant: 'לא רלוונטי',
};

export interface InquiryInfo {
  id: number;
  kindergartenId: number;
  kindergartenName: string;
  kindergartenColor: string | null;
  schoolYearId: number;
  schoolYearName: string;
  parentName: string;
  phone: string | null;
  email: string | null;
  childName: string | null;
  childBirthDate: string | null;
  desiredStartDate: string | null;
  source: string | null;
  notes: string | null;
  status: InquiryStatus;
  visitAt: string | null;
  visitReminderSentAt: string | null;
  createdAt: string;
  formId: number | null;
  formState: FormState;
  formNeedsReview: boolean;
  childId: number | null;
  registrationStatus: RegistrationStatus | null;
  /** Opens WhatsApp with a greeting to the parent (free; the manager presses send). */
  whatsAppLink: string | null;
  /** Opens WhatsApp with a ready reminder of the visit, when a visit is coming. */
  visitReminderWhatsAppLink: string | null;
}

export interface SaveInquiryRequest {
  kindergartenId: number;
  schoolYearId: number;
  parentName: string;
  phone: string | null;
  email: string | null;
  childName: string | null;
  childBirthDate: string | null;
  desiredStartDate: string | null;
  source: string | null;
  notes: string | null;
}

export interface SignFormRequest {
  signerName: string;
  signerNationalId: string;
  agree: boolean;
  signature: string;
  contentHash: string | null;
}

/** The kindergarten's details for the contract. */
export interface KindergartenContractDetails {
  address: string | null;
  operatorName: string | null;
  operatorNationalId: string | null;
}

export interface RegistrationsOverview {
  year: SchoolYearInfo;
  places: PlacesInfo;
  rows: RegistrationRow[];
}

/** A school year, September to August. */
export interface SchoolYearInfo {
  id: number;
  /** 2026 = September 2026 to August 2027. */
  startYear: number;
  /** The Hebrew year, e.g. "תשפ״ז". */
  name: string;
  /** e.g. "תשפ״ז (2026–2027)". */
  label: string;
  isCurrent: boolean;
}

/** A child's price and late pickup in a school year. */
export interface RenewalTerms {
  basePrice: number;
  discountType: DiscountType;
  discountValue: number;
  monthlyPrice: number;
  latePickupOptionId: number | null;
  latePickupName: string | null;
  depositAmount: number;
}

export interface RenewalRow {
  childId: number;
  firstName: string;
  lastName: string;
  familyName: string;
  /** Last year's terms; null for a child who started this year. */
  previous: RenewalTerms | null;
  /** This year's terms; null until the manager approves. */
  renewed: RenewalTerms | null;
  suggested: RenewalTerms;
  /** The status of this year's registration, once renewed. */
  status: RegistrationStatus | null;
}

export interface RenewalsInfo {
  year: SchoolYearInfo;
  tiers: LatePickupOptionInfo[];
  children: RenewalRow[];
  places: PlacesInfo;
}

export interface RenewChild {
  childId: number;
  basePrice: number;
  discountType: DiscountType;
  discountValue: number;
  latePickupOptionId: number | null;
  depositAmount: number;
  /** The deposit was already paid: registered at once. */
  depositPaid: boolean;
}

export type DiscountType = 'None' | 'Fixed' | 'Percent';

/** The child's registration for one school year: price, status and deposit. */
export interface PriceInfo {
  schoolYearId: number;
  schoolYearName: string;
  basePrice: number;
  discountType: DiscountType;
  discountValue: number;
  monthlyPrice: number;
  registrationId: number;
  status: RegistrationStatus;
  depositAmount: number;
  depositDueDate: string | null;
  depositPaidDate: string | null;
}

export interface ParentInfo {
  id: number;
  firstName: string;
  lastName: string;
  phone: string | null;
  email: string | null;
  isPrimaryContact: boolean;
}

export interface ChildDetails {
  id: number;
  firstName: string;
  lastName: string;
  nationalIdMasked: string | null;
  birthDate: string | null;
  kindergartenId: number;
  kindergartenName: string;
  kindergartenColor: string | null;
  familyId: number;
  familyName: string;
  startDate: string;
  endDate: string | null;
  adaptationHours: number;
  deposit: number;
  notes: string | null;
  currentPrice: PriceInfo | null;
  parents: ParentInfo[];
  extendedDayNow: boolean;
  extendedDays: ExtendedDayInfo[];
  latePickups: LatePickupInfo[];
  /** The price in each school year, oldest first. */
  prices: PriceInfo[];
  /** Leaving from June on: by the contract the family pays until the end of the year, unless exempt. */
  noRefund: { fromDate: string; exempt: boolean; billedUntil: string } | null;
}

/** Months with late pickup, in one tier. "yyyy-MM-01"; toMonth null = not stopped. */
export interface ExtendedDayInfo {
  id: number;
  fromMonth: string;
  /** The last month, in the same school year. */
  toMonth: string;
  option: LatePickupOptionInfo;
}

/** A late pickup tier. Times arrive as "HH:mm:ss". */
export interface LatePickupOptionInfo {
  id: number;
  kindergartenId: number | null;
  name: string;
  minutesAfterClose: number;
  monthlyPrice: number;
  /** Closing time plus the tier on a usual day, e.g. "16:30:00"; null without a kindergarten. */
  untilTime: string | null;
}

export interface KindergartenLatePickupOptions {
  /** The kindergarten has no tiers of its own, so the defaults apply. */
  usesDefault: boolean;
  options: LatePickupOptionInfo[];
}

export interface SaveLatePickupOptionRequest {
  /** The school year of a new tier. */
  schoolYearId: number;
  kindergartenId: number | null;
  name: string;
  minutesAfterClose: number;
  monthlyPrice: number;
}

/** A kindergarten's hours on one day. 0 = Sunday. */
export interface DayHoursInfo {
  dayOfWeek: number;
  isOpen: boolean;
  openTime: string | null;
  closeTime: string | null;
  latePickupAllowed: boolean;
}

export interface LatePickupInfo {
  id: number;
  pickupDate: string;
  pickedUpAt: string;
  expectedBy: string;
  minutesLate: number;
  fineAmount: number;
  notes: string | null;
}

export interface RecordLatePickupRequest {
  pickupDate: string;
  pickedUpAt: string;
  notes: string | null;
}

/** One setting: the general value, the kindergarten's own (if any), and the one in force. */
export interface SettingItem {
  key: string;
  label: string;
  unit: string;
  generalValue: number | null;
  kindergartenValue: number | null;
  effectiveValue: number | null;
}

export interface CreateChildRequest {
  familyId: number;
  kindergartenId: number;
  firstName: string;
  lastName: string;
  nationalId: string | null;
  birthDate: string | null;
  startDate: string;
  adaptationHours: number;
  deposit: number;
  basePrice: number | null;
  discountType: DiscountType;
  discountValue: number;
  notes: string | null;
  /** A late pickup tier from the first month, or null. */
  latePickupOptionId: number | null;
  /** The deposit was already paid: registered at once (if there is a place). */
  depositPaid: boolean;
  depositPaidDate: string | null;
}

export interface UpdateChildRequest {
  firstName: string;
  lastName: string;
  nationalId: string | null;
  birthDate: string | null;
  endDate: string | null;
  notes: string | null;
  /** Exempt from paying until the end of the year after leaving in June or later. */
  noRefundExempt?: boolean | null;
}

export type ChargeLineType =
  | 'Monthly' | 'FirstPayment' | 'Deposit' | 'August' | 'Camp' | 'ExtendedDay' | 'LateFine' | 'Extra' | 'Credit';

export interface ChargeLinePreview {
  type: ChargeLineType;
  description: string;
  quantity: number;
  unitPrice: number;
  amount: number;
}

export interface ChargePreview {
  childId: number;
  month: string;
  lines: ChargeLinePreview[];
  total: number;
  /** Why there are no lines, e.g. a renewal that was not approved. */
  notice: string | null;
}

/** ASP.NET Core's validation error response (RFC 9457 problem details). */
export interface ValidationProblem {
  title: string;
  status: number;
  errors?: Record<string, string[]>;
  detail?: string;
}

// ---- The operator and the holiday calendar ----

/** The operator of all the kindergartens, for the contracts. */
export interface OperatorInfo {
  name: string | null;
  nationalId: string | null;
  /** PNG data URL. */
  signature: string | null;
  signatureUpdatedAt: string | null;
}

export interface SaveOperatorRequest {
  name: string | null;
  nationalId: string | null;
  /** A new signature, '' to delete it, or null to keep it. */
  signature: string | null;
}

export type CalendarEventKind = 'Holiday' | 'Camp' | 'Special';

export const CALENDAR_KIND_TEXT: Record<CalendarEventKind, string> = {
  Holiday: 'חופשה, הגן סגור',
  Camp: 'קייטנה',
  Special: 'יום מיוחד',
};

export interface CalendarEventInfo {
  id: number;
  kind: CalendarEventKind;
  title: string;
  fromDate: string;
  toDate: string;
  notes: string | null;
}

export interface SaveCalendarEventRequest {
  kind: CalendarEventKind;
  title: string;
  fromDate: string;
  toDate: string | null;
  notes: string | null;
}

/** For a kindergarten without its own calendar this is the general one (isOwn false). */
export interface CalendarInfo {
  id: number | null;
  schoolYearId: number;
  kindergartenId: number | null;
  isOwn: boolean;
  events: CalendarEventInfo[];
  approvedAt: string | null;
  changedSinceApproval: boolean;
  sentAt: string | null;
  sentCount: number;
  kindergartens: string[];
  familyCount: number;
}

export interface CalendarParentInfo {
  name: string;
  email: string | null;
  phone: string | null;
  whatsAppLink: string | null;
}

export interface CalendarFamilyInfo {
  familyId: number;
  familyName: string;
  kindergartenName: string;
  children: string;
  parents: CalendarParentInfo[];
}

export interface CalendarRecipients {
  text: string;
  families: CalendarFamilyInfo[];
}

export interface ApproveCalendarResult {
  emailsSent: number;
  familiesWithoutEmail: number;
  calendar: CalendarInfo;
}

// ---- The staff of a kindergarten in a year (the number of children comes from it) ----

export interface StaffMemberInfo {
  id: number;
  employeeId: number | null;
  isOperator: boolean;
  name: string;
  /** The share of a position in this kindergarten: 1 = full, 0.5 = half. */
  share: number;
  otherKindergartens: string[];
}

export interface StaffInfo {
  members: StaffMemberInfo[];
  /** The shares added up, e.g. 2.5. */
  positions: number;
  /** Whole positions, which count: 2. */
  staffCounted: number;
  childrenPerStaff: number;
  /** The kindergarten's maximum; 0 = none. */
  maximum: number;
  capacity: number;
  children: number;
  staffNeeded: number;
  candidates: { employeeId: number | null; name: string }[];
}

/** A day with its Hebrew date, and the holidays and special days on it. */
export interface CalendarDayInfo {
  date: string;
  hebrewDay: string;
  hebrewMonth: string;
  hebrewDate: string;
  special: { name: string; kind: 'Jewish' | 'Israeli' | 'International' }[];
}

export interface StaffContactInfo {
  employeeId: number | null;
  isOperator: boolean;
  name: string;
  share: number;
  phone: string | null;
  email: string | null;
  whatsAppLink: string | null;
  otherKindergartens: string[];
}

/** The staff of a kindergarten in a month, and the children and staff they need. */
export interface MonthStaffInfo {
  month: string;
  members: StaffContactInfo[];
  positions: number;
  childrenPerStaff: number;
  maximum: number;
  children: number;
  staffNeeded: number;
  missing: number;
  openTime: string | null;
  closeTime: string | null;
  late: { name: string; until: string; children: number; staffNeeded: number }[];
}
