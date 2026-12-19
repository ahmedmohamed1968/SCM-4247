
$ErrorActionPreference = "Stop"

if ($env:SCM_BASE_URL) { $BaseUrl = $env:SCM_BASE_URL } else { $BaseUrl = "http://127.0.0.1:5098" }


Write-Host "`nTEST 1: Login as Admin" -ForegroundColor Cyan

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

Write-Host "PASS: Admin login" -ForegroundColor Green


Write-Host "`nTEST 2: Reject request without JWT" -ForegroundColor Cyan

$status = 0

try {
    Invoke-WebRequest `
        -Uri "$BaseUrl/api/transactions" `
        -Method Get `
        -ErrorAction Stop | Out-Null

    $status = 200
}
catch {
    if ($null -ne $_.Exception.Response) {
        $status = [int]$_.Exception.Response.StatusCode
    }
    else {
        throw
    }
}

if ($status -ne 401) {
    throw "Expected HTTP 401, but received HTTP $status"
}

Write-Host "PASS: Unauthorized request rejected with 401" -ForegroundColor Green


Write-Host "`nTEST 3: Reject inventory reservation for normal user" -ForegroundColor Cyan

$userLoginBody = @{
    username = "user"
    password = "user123"
} | ConvertTo-Json

$userLogin = Invoke-RestMethod `
    -Uri "$BaseUrl/api/auth/login" `
    -Method Post `
    -ContentType "application/json" `
    -Body $userLoginBody

if ($userLogin.role -ne "User") {
    throw "User login test failed"
}

$userHeaders = @{
    Authorization = "Bearer $($userLogin.token)"
}

$userReservationBody = @{
    transactionId = "USER-TEST-" + [guid]::NewGuid().ToString("N").Substring(0,8)
    resourceId = "4247-R1"
    quantity = 1
} | ConvertTo-Json

$status = 0

try {
    Invoke-RestMethod `
        -Uri "$BaseUrl/api/inventory/reserve" `
        -Method Post `
        -Headers $userHeaders `
        -ContentType "application/json" `
        -Body $userReservationBody `
        -ErrorAction Stop | Out-Null

    $status = 200
}
catch {
    if ($null -ne $_.Exception.Response) {
        $status = [int]$_.Exception.Response.StatusCode
    }
    else {
        throw
    }
}

if ($status -ne 403) {
    throw "Expected HTTP 403, but received HTTP $status"
}

Write-Host "PASS: Normal user rejected with 403" -ForegroundColor Green


Write-Host "`nTEST 4: Create transaction through REST and gRPC" -ForegroundColor Cyan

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

Write-Host "PASS: Transaction created successfully" -ForegroundColor Green
Write-Host "Transaction ID: $transactionId"


Write-Host "`nTEST 5: Create inventory reservation before Reset" -ForegroundColor Cyan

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

Write-Host "PASS: Admin inventory reservation created" -ForegroundColor Green


Write-Host "`nTEST 6: Reset inventory" -ForegroundColor Cyan

$reset = Invoke-RestMethod `
    -Uri "$BaseUrl/api/inventory/reset" `
    -Method Post `
    -Headers $headers

if (-not $reset.success) {
    throw "Inventory Reset test failed"
}

Write-Host "PASS: Inventory Reset successful" -ForegroundColor Green


Write-Host "`nTEST 7: Verify original capacities" -ForegroundColor Cyan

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

Write-Host "PASS: All inventory capacities restored" -ForegroundColor Green


Write-Host "`nTEST 8: Verify old reservation was deactivated" -ForegroundColor Cyan

$status = 0

try {
    Invoke-RestMethod `
        -Uri "$BaseUrl/api/inventory/release/$resetTransactionId" `
        -Method Delete `
        -Headers $headers `
        -ErrorAction Stop | Out-Null

    $status = 200
}
catch {
    if ($null -ne $_.Exception.Response) {
        $status = [int]$_.Exception.Response.StatusCode
    }
    else {
        throw
    }
}

if ($status -ne 400) {
    throw "Expected HTTP 400, but received HTTP $status"
}

Write-Host "PASS: Old reservation cannot be released after Reset" -ForegroundColor Green


Write-Host "`nALL 8 INTEGRATION TESTS PASSED" -ForegroundColor Green
