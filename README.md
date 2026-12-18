\# SCM-4247 — Retail Microservices System



\## 1. Project Information



\- \*\*Assignment Number:\*\* 4247

\- \*\*Project:\*\* Retail

\- \*\*Service A:\*\* Order / Transaction Service

\- \*\*Service B:\*\* Inventory Service

\- \*\*Kubernetes Namespace:\*\* `scm-4247`

\- \*\*.NET Target Framework:\*\* `net11.0`



\## 2. Project Overview



This project implements a retail microservices system consisting of two independent services.



\- \*\*Service A:\*\* Manages transactions and exposes REST, SOAP, and WebSocket interfaces.

\- \*\*Service B:\*\* Manages inventory availability and reservation operations through gRPC.



Service A communicates with Service B using a strongly typed gRPC client.



\## 3. Architecture



| Component | Responsibility | Communication |

|---|---|---|

| Service A | Transaction management | REST |

| Service A | Inventory availability interface | SOAP |

| Service A | Real-time notifications | WebSocket |

| Service B | Inventory management | gRPC |

| Authentication | User authentication and authorization | JWT |

| Deployment | Containerization and orchestration | Docker / Kubernetes |



\## 4. Assignment Configuration



The project uses the following configuration:



| Setting | Value |

|---|---|

| Assignment Number | 4247 |

| Project Name | Retail |

| Namespace | `scm-4247` |

| Resource 1 | `4247-R1` |

| Resource 1 Capacity | 4267 |

| Resource 2 | `4247-R2` |

| Resource 2 Capacity | 4272 |

| Resource 3 | `4247-R3` |

| Resource 3 Capacity | 4277 |



\### Business Rule



Resource 1 must retain at least \*\*2 units\*\* after a reservation.



The inventory service validates reservation operations to prevent violating this rule.



\## 5. Authentication and Authorization



The system uses JWT bearer authentication.



Demo accounts:



| Username | Password | Role |

|---|---|---|

| admin | admin123 | Admin |

| user | user123 | User |



\- Authenticated users can access protected transaction and inventory endpoints.

\- Inventory adjustment and release operations require the Admin role.

\- Transaction update and delete operations require the Admin role.

\- WebSocket connections require a valid JWT.



\*\*Security note:\*\* Demo credentials are for assignment testing only. JWT signing keys must be provided through runtime environment variables or Kubernetes Secrets. Never commit `.env` or real secrets to source control.



\## 6. Service Interfaces



\### REST API



Base path:



`/api`



Main endpoints include:



\- `POST /api/auth/login` — Authenticate and obtain a JWT.

\- `/api/transactions` — Create and retrieve transactions.

\- `/api/Inventory` — Inventory reservation and availability operations.



Protected endpoints require:



`Authorization: Bearer <JWT\_TOKEN>`



\### SOAP API



The availability SOAP service is hosted at:



`/AvailabilityService.asmx`



WSDL:



`/AvailabilityService.asmx?wsdl`



The SOAP service retrieves inventory availability through the gRPC service and returns SOAP responses or faults for invalid requests.



\### WebSocket API



WebSocket endpoint:



`/ws`



Clients authenticate using the `access\_token` query parameter.



Subscription message example:



```json

{

&#x20; "action": "subscribe",

&#x20; "resourceId": "4247-R1"

}

```



The server confirms valid subscriptions and rejects unknown resource IDs.



REST transaction events are sent to subscribed clients as real-time notifications.



\### gRPC API



Service B exposes typed gRPC operations for inventory availability and reservation management, including:



\- Get availability

\- Reserve inventory

\- Adjust reservations

\- Release reservations



\## 7. Running the Project



\### Prerequisites



\- .NET SDK 11

\- Docker Desktop

\- Kubernetes enabled in Docker Desktop

\- kubectl



\### Run with Docker Compose



Create a local `.env` file using `.env.example` as a template and provide a secure JWT key.



Then run:



```powershell

docker compose build

docker compose up -d

```



To stop the containers:



```powershell

docker compose down

```



\### Deploy to Kubernetes



The Kubernetes manifests are located in the `k8s` directory.



The deployment uses:



\- Namespace: `scm-4247`

\- Service A deployment and service

\- Service B deployment and service

\- Kubernetes Secret for the JWT signing key



The deployment automation script is:



```powershell

.\\build-and-deploy.ps1

```



\## 8. Testing



The repository includes:



\- `integration-test.ps1` — Integration tests for authentication, unauthorized access, and transaction creation.

\- `WebSocketClient` — Persistent console client for WebSocket subscriptions and notifications.



Verified scenarios include:



| Test | Expected Result | Status |

|---|---|---|

| Admin login | JWT returned | Passed |

| Request without JWT | HTTP 401 | Passed |

| User attempts Admin-only operation | HTTP 403 | Passed |

| Create transaction | Transaction created | Passed |

| Invalid WebSocket resource | Error: Resource not found | Passed |

| Valid WebSocket resource | Subscription successful | Passed |

| REST transaction event | WebSocket notification received | Passed |



\## 9. Repository Structure



```text

SCM-4247/

├── ServiceA/

│   ├── Controllers/

│   ├── Data/

│   ├── Services/

│   └── Dockerfile

├── ServiceB/

│   ├── Protos/

│   └── Dockerfile

├── WebSocketClient/

├── k8s/

├── docker-compose.yml

├── build-and-deploy.ps1

├── integration-test.ps1

├── assignment-config.json

├── .env.example

├── .gitignore

└── README.md

```



\## 10. Version Control



The source code is maintained in GitHub.



Repository:



https://github.com/ahmedmohamed1968/SCM-4247
