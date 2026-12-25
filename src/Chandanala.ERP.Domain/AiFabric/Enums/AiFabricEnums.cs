namespace Chandanala.ERP.Domain.AiFabric.Enums;

public enum AiModelTier
{
    Deterministic = 1,
    Fast = 2,
    Standard = 3,
    Reasoning = 4,
    Audit = 5
}

public enum AiBudgetScope
{
    Request = 1,
    User = 2,
    Module = 3,
    Daily = 4,
    Monthly = 5,
    Organization = 6
}

public enum AiBudgetAction
{
    AlertOnly = 1,
    DowngradeModel = 2,
    Block = 3
}

public enum AiCacheStatus
{
    Miss = 1,
    PromptCacheHit = 2,
    ResponseCacheHit = 3,
    SemanticCacheHit = 4,
    Bypassed = 5
}

public enum AiUsageStatus
{
    Succeeded = 1,
    Failed = 2,
    BudgetBlocked = 3,
    DeterministicBypass = 4
}
