export interface Limits {
  maxTrees: number | null;
  maxGreenAreas: number | null;
  maxAiRequestsPerMonth: number | null;
  maxStorageMb: number | null;
}

export interface UserRow {
  id: number;
  username: string;
  email: string;
  role: 'User' | 'Admin' | string;
  createdAt: string | null;
  lastLoginAt: string | null;
  lastActivityAt: string | null;
  isSuspended: boolean;
  suspendedReason: string;
  planId: number | null;
  planKey: string;
  planName: string;
  hasSubscription: boolean;
  subscriptionStatus: string;
  billingInterval: string;
  monthlyRevenueCents: number;
  greenAreas: number;
  trees: number;
  inspections: number;
  images: number;
  storageBytes: number;
  activeShareLinks: number;
  aiRequestsThisMonth: number;
  limits: Limits;
  overLimit: string[];
  isDemo: boolean;
}

export interface Subscription {
  id: number;
  userId: number;
  planId: number;
  status: string;
  billingInterval: string;
  startedAt: string;
  trialEndsAt: string | null;
  currentPeriodEnd: string | null;
  canceledAt: string | null;
  discountPercent: number;
  maxTreesOverride: number | null;
  maxGreenAreasOverride: number | null;
  maxAiRequestsPerMonthOverride: number | null;
  maxStorageMbOverride: number | null;
  notes: string;
}

export interface Invoice {
  id: number;
  number: string;
  userId: number;
  planId: number | null;
  description: string;
  periodStart: string;
  periodEnd: string;
  amountCents: number;
  taxRatePercent: number;
  currency: string;
  status: string;
  issuedAt: string;
  dueAt: string | null;
  paidAt: string | null;
}

export interface UserDetail {
  user: UserRow;
  subscription: Subscription | null;
  invoices: Invoice[];
  monthly: { month: string; inspections: number; aiRequests: number }[];
}

export interface Plan {
  id: number;
  key: string;
  name: string;
  description: string;
  priceMonthlyCents: number;
  priceYearlyCents: number;
  currency: string;
  maxTrees: number | null;
  maxGreenAreas: number | null;
  maxAiRequestsPerMonth: number | null;
  maxStorageMb: number | null;
  maxShareLinks: number | null;
  features: string;
  isActive: boolean;
  isDefault: boolean;
  sortOrder: number;
}

export interface PlanRow {
  plan: Plan;
  subscribers: number;
  mrrCents: number;
}

export interface Stats {
  users: { total: number; new30Days: number; active30Days: number; suspended: number; paying: number; trialing: number; overLimit: number; openAccountRequests: number };
  revenue: { mrrCents: number; arrCents: number; openInvoicesCents: number; arpuCents: number };
  content: {
    greenAreas: number;
    trees: number;
    inspections: number;
    inspections30Days: number;
    images: number;
    storageBytes: number;
    activeShareLinks: number;
    overdueTrees: number;
  };
  ai: { requests30Days: number; estimatedCost30DaysCents: number };
  planDistribution: { plan: string; users: number; mrrCents: number }[];
}

export interface ActivityDay {
  date: string;
  inspections: number;
  activeUsers: number;
  newUsers: number;
  aiRequests: number;
  aiFailures: number;
}

export interface ShareLinkRow {
  id: number;
  userId: number;
  username: string;
  greenAreaId: number;
  greenAreaName: string;
  createdAt: string;
  expiresAt: string | null;
  revokedAt: string | null;
  lastAccessedAt: string | null;
  accessCount: number;
  status: 'active' | 'expired' | 'revoked';
}

export interface AuditEntry {
  id: number;
  createdAt: string;
  adminUserId: number | null;
  adminUsername: string;
  action: string;
  target: string;
  details: string;
  ipAddress: string;
  success: boolean;
}

export interface FeatureFlag {
  id: number;
  key: string;
  description: string;
  enabled: boolean;
  rolloutPercent: number;
  planKeys: string;
  userIds: string;
  updatedAt: string;
}

export interface Announcement {
  id: number;
  title: string;
  body: string;
  level: string;
  isPublished: boolean;
  startsAt: string | null;
  endsAt: string | null;
  planKeys: string;
  createdAt: string;
}

export interface AiUsage {
  days: number;
  costPerRequestCents: number;
  totals: {
    requests: number;
    failures: number;
    successRate: number;
    avgDurationMs: number;
    images: number;
    uniqueUsers: number;
    estimatedCostCents: number;
  };
  byKind: { kind: string; requests: number }[];
  daily: { date: string; requests: number; failures: number; inspection: number; tree: number }[];
  topUsers: {
    userId: number;
    username: string;
    planName: string;
    requests: number;
    failures: number;
    thisMonth: number;
    monthlyLimit: number | null;
    estimatedCostCents: number;
  }[];
}

export interface SystemStatus {
  checkedAt: string;
  database: {
    status: string;
    provider: string;
    latencyMs: number | null;
    sizeBytes: number | null;
    volumeBytes: number;
    pendingMigrations: string[];
  };
  aiService: { status: string; detail: string; latencyMs: number | null };
  runtime: {
    environment: string;
    railwayEnvironment: string;
    commit: string;
    commitMessage: string;
    deploymentId: string;
    startedAt: string;
    uptimeSeconds: number;
    dotnet: string;
    memoryMb: number;
  };
  checks: { name: string; status: 'ok' | 'warn' | 'error'; detail: string }[];
  counts: Record<string, number>;
}

export interface Setting {
  key: string;
  value: string;
  defaultValue: string;
  description: string;
}

export interface AccountRequest {
  id: number;
  name: string;
  email: string;
  company: string;
  phone: string;
  message: string;
  status: 'open' | 'approved' | 'rejected' | string;
  createdAt: string;
  ipAddress: string;
  handledAt: string | null;
  handledBy: string;
  createdUserId: number | null;
  note: string;
}

export interface AccountRequestList {
  open: number;
  items: AccountRequest[];
}

/** Antwort beim Anlegen eines Kontos oder neuen Passwort. Das Passwort gibt es nur hier. */
export interface CreatedAccount {
  id: number;
  username: string;
  email: string;
  password: string;
}

export interface DemoStatus {
  enabled: boolean;
  available: boolean;
  userId: number | null;
  lastResetAt: string | null;
  nextResetAt: string | null;
  resetHours: number;
  problem: string | null;
  maxAiRequestsPerDay: number;
  counts: {
    greenAreas: number;
    trees: number;
    inspections: number;
    images: number;
    aiRequestsLast24h: number;
    lastLoginAt: string | null;
  } | null;
}
