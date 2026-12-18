
$ErrorActionPreference = "Stop"

$BaseUrl = "http://localhost:5099"

Write-Host "TEST 1: Login as Admin"

$loginBody = @{
    username = "admin"
    password = "admin123"
} | ConvertTo-Json

$login = Invoke-RestMethod `
    -Uri "$BaseUrl/api/auth/login" `
    -Method Post `
    -ContentType "application/json" `
    -Body $loginBody

if ($login.role -ne "Admin") {
    throw "Admin login test failed"
}

$headers = @{
    Authorization = "Bearer $($login.token)"
}

Write-Host "PASS: Admin login"

Write-Host "TEST 2: Reject request without JWT"

try {
    Invoke-RestMethod -Uri "$BaseUrl/api/transactions" -Method Get
    throw "Unauthorized request was accepted"
}
catch {
    $status = [int]$_.Exception.Response.StatusCode
    if ($status -ne 401) { throw }
    Write-Host "PASS: Unauthorized request rejected with 401"
}

Write-Host "TEST 3: Create transaction through REST and gRPC"

$transactionId = "TEST-" + [guid]::NewGuid().ToString("N").Substring(0,8)

$transactionBody = @{
    transactionId = $transactionId
    resourceId = "4247-R1"
    quantity = 5
} | ConvertTo-Json

$result = Invoke-RestMethod `
    -Uri "$BaseUrl/api/transactions" `
    -Method Post `
    -Headers $headers `
    -ContentType "application/json" `
    -Body $transactionBody

if ($result.status -ne "Active") {
    throw "Transaction creation test failed"
}

Write-Host "PASS: Transaction created successfully"
Write-Host "Transaction ID: $transactionId"

Write-Host "ALL INTEGRATION TESTS PASSED"
