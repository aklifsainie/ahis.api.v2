# Initial Superadmin bootstrap

Run from the repository root with an approved, migrated database containing the eligible account.

```powershell
$env:ConnectionStrings__DefaultConnection = Read-Host 'Database connection string' -MaskInput
$env:Identity__Bootstrap__SuperadminEmail = Read-Host 'Email of the account to promote'

try {
    dotnet run --project .\ahis.template.api\ahis.template.api.csproj `
        --launch-profile https
}
finally {
    Remove-Item Env:Identity__Bootstrap__SuperadminEmail, Env:ConnectionStrings__DefaultConnection
}
```
