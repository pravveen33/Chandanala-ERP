## Summary
<!-- Briefly describe what this PR changes and why. -->

## Change Scope
- [ ] Domain
- [ ] Application
- [ ] Infrastructure
- [ ] Web
- [ ] Finance
- [ ] Pharmacy
- [ ] AI (`AiFabric` / `DocIntel`)

## Governance & Invariants
References: `.github/instructions/CHANDANALA_CORE.instructions.md`, `.github/architecture/rules.md`, `scripts/verify-invariants.ps1`

### Deterministic Checks
- [ ] `dotnet build "CHANDANALA-CORE.slnx"` passes with 0 errors
- [ ] `dotnet test "CHANDANALA-CORE.slnx" --no-build --nologo` passes
- [ ] `dotnet format "CHANDANALA-CORE.slnx" --verify-no-changes --no-restore` passes
- [ ] `pwsh -NoProfile -File "./scripts/verify-invariants.ps1"` passes (`ENG-INVARIANTS-001`)
- [ ] `Chandanala.ERP.Conformance.Tests` (`Run Conformance Tests`) passes

### Security & Supply-Chain Checks
- [ ] CodeQL analysis passes (`.github/workflows/codeql.yml`)
- [ ] Gitleaks secret scan passes (`.github/workflows/gitleaks.yml`)
- [ ] Trivy filesystem scan passes (`.github/workflows/trivy.yml`)
- [ ] SBOM generation passes (`.github/workflows/sbom.yml`)
- [ ] `dotnet list "CHANDANALA-CORE.slnx" package --vulnerable --include-transitive` reviewed

### Independent Read-Only AI Review (`production_authority: false`)
- [ ] Reviewed using read-only AI review (`Qodo` / `Claude` / `.github/prompts/review-pr.prompt.md`) with `production_authority: false`
- [ ] All `FAIL` / `WARN` findings resolved or explicitly dispositioned

### Human Approval Boundary
- [ ] Mandatory human approval (`G7`) obtained before merge (`G8`)
