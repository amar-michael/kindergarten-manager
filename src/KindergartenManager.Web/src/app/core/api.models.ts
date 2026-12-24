// The shapes of the JSON the API returns. They mirror the C# records in
// src/KindergartenManager.Api/Contracts. Dates arrive as "yyyy-MM-dd" strings.

export interface KindergartenSummary {
  id: number;
  name: string;
  address: string | null;
  activeChildren: number;
  /** "#RRGGBB", or null for the default gold. */
  themeColor: string | null;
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
  /** Stays until 16:30 this month. */
  extendedDayNow: boolean;
}

export type DiscountType = 'None' | 'Fixed' | 'Percent';

export interface PriceInfo {
  basePrice: number;
  discountType: DiscountType;
  discountValue: number;
  monthlyPrice: number;
  validFrom: string;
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
}

/** Months with the 16:30 addition. "yyyy-MM-01"; toMonth null = not stopped. */
export interface ExtendedDayInfo {
  id: number;
  fromMonth: string;
  toMonth: string | null;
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
  extendedDay: boolean;
}

export interface UpdateChildRequest {
  firstName: string;
  lastName: string;
  nationalId: string | null;
  birthDate: string | null;
  endDate: string | null;
  notes: string | null;
}

export type ChargeLineType =
  | 'Monthly' | 'FirstPayment' | 'Deposit' | 'August' | 'Camp' | 'ExtendedDay' | 'Extra' | 'Credit';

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
}

/** ASP.NET Core's validation error response (RFC 9457 problem details). */
export interface ValidationProblem {
  title: string;
  status: number;
  errors?: Record<string, string[]>;
  detail?: string;
}
