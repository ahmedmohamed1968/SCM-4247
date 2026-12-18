
$ErrorActionPreference = "Stop"

$BaseUrl = "http://127.0.0.1:5101"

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

Write-Host "TEST 4: Create inventory reservation before Reset"

$resetTransactionId = "RESET-" + [guid]::NewGuid().ToString("N").Substring(0,8)

$reservationBody = @{
    transactionId = $resetTransactionId
    resourceId = "4247-R1"
    quantity = 5
} | ConvertTo-Json

$reservation = Invoke-RestMethod `
    -Uri "$BaseUrl/api/inventory/reserve" `
    -Method Post `
    -Headers $headers `
    -ContentType "application/json" `
    -Body $reservationBody

if (-not $reservation.success) {
    throw "Inventory reservation test failed"
}

Write-Host "PASS: Inventory reservation created"

Write-Host "TEST 5: Reset inventory"

$reset = Invoke-RestMethod `
    -Uri "$BaseUrl/api/inventory/reset" `
    -Method Post `
    -Headers $headers

if (-not $reset.success) {
    throw "Inventory Reset test failed"
}

Write-Host "PASS: Inventory Reset successful"

Write-Host "TEST 6: Verify original capacities"

$expectedCapacities = @{
    "4247-R1" = 4267
    "4247-R2" = 4272
    "4247-R3" = 4277
}

foreach ($resourceId in $expectedCapacities.Keys) {
    $availability = Invoke-RestMethod `
        -Uri "$BaseUrl/api/inventory/$resourceId" `
        -Method Get `
        -Headers $headers

    if ($availability.remaining -ne $expectedCapacities[$resourceId]) {
        throw "Reset capacity verification failed for $resourceId"
    }
}

Write-Host "PASS: All inventory capacities restored"

Write-Host "TEST 7: Verify old reservation was deactivated"

$releaseFailedAsExpected = $false

try {
    Invoke-RestMethod `
        -Uri "$BaseUrl/api/inventory/release/$resetTransactionId" `
        -Method Delete `
        -Headers $headers
}
catch {
    $status = [int]$_.Exception.Response.StatusCode

    if ($status -eq 400) {
        $releaseFailedAsExpected = $true
    }
    else {
        throw
    }
}

if (-not $releaseFailedAsExpected) {
    throw "Old reservation was not deactivated by Reset"
}

Write-Host "PASS: Old reservation cannot be released after Reset"

Write-Host "ALL INTEGRATION TESTS PASSED"
