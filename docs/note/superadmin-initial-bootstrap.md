$env:ConnectionStrings__DefaultConnection = Read-Host 'Clean database connection string' -MaskInput
$env:Identity__Bootstrap__SuperadminEmail = Read-Host 'Email of the account to promote'

try {
    dotnet run --project .\finance.tracker.api\finance.tracker.api.csproj `
        --launch-profile FinanceTracker.Api
}
finally {
    Remove-Item Env:Identity__Bootstrap__SuperadminEmail, Env:ConnectionStrings__DefaultConnection
}