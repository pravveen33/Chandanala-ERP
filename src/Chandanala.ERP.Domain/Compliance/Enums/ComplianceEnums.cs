namespace Chandanala.ERP.Domain.Compliance.Enums;

public enum RegulatoryScheduleType
{
    None = 0,
    ScheduleG = 1,
    ScheduleH = 2,
    ScheduleH1 = 3,
    ScheduleX = 4,
    ScheduleC = 5,
    ScheduleC1 = 6,
    ScheduleK = 7
}

public enum ControlledSubstanceType
{
    None = 0,
    NdpsControlled = 1
}

public enum RuleApprovalStatus
{
    Draft = 0,
    PendingVerification = 1,
    Verified = 2,
    Superseded = 3
}

public enum PrescriptionStatus
{
    Draft = 0,
    PendingPharmacistReview = 1,
    Verified = 2,
    Rejected = 3,
    PartiallyDispensed = 4,
    FullyDispensed = 5,
    Expired = 6
}
