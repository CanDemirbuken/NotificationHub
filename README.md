# NotificationHub

NotificationHub is a message-driven notification system built with .NET 10, RabbitMQ, SQL Server, and Entity Framework Core.

The project demonstrates asynchronous notification processing, message-oriented architecture, and reliable messaging patterns using the native RabbitMQ .NET client.

NotificationHub supports three notification types:

- Email
- SMS
- Push Notification

The project is designed as a hands-on learning and portfolio project focused on RabbitMQ and backend software architecture. Notification delivery will be simulated without integrating external providers.

## Technology Stack

- .NET 10 LTS
- C#
- ASP.NET Core Web API
- .NET Worker Service
- RabbitMQ
- RabbitMQ.Client
- Microsoft SQL Server
- Entity Framework Core (Code First)
- Swagger / OpenAPI
- Dependency Injection

## Solution Structure

```text
NotificationHub
├── NotificationHub.API
├── NotificationHub.Core
├── NotificationHub.Infrastructure
└── NotificationHub.Worker
```

| Project | Responsibility |
|---|---|
| NotificationHub.API | REST API and notification management endpoints |
| NotificationHub.Core | Domain entities, enums, interfaces, DTOs, and message contracts |
| NotificationHub.Infrastructure | Database persistence, RabbitMQ infrastructure, and service implementations |
| NotificationHub.Worker | Background message consumption and notification processing |

## Architecture

The application follows a layered architecture with clear separation of responsibilities.

```mermaid
flowchart TD
    Client[Client / Swagger] --> API[NotificationHub.API]
    API --> Service[Notification Service]
    Service --> DB[(SQL Server)]
    Service --> Publisher[RabbitMQ Publisher]

    Publisher --> Exchange[Direct Exchange]

    Exchange -->|email| EQ[Email Queue]
    Exchange -->|sms| SQ[SMS Queue]
    Exchange -->|push| PQ[Push Queue]

    EQ -.-> EC[Email Consumer]
    SQ -.-> SC[SMS Consumer]
    PQ -.-> PC[Push Consumer]

    EC -.-> Worker[NotificationHub.Worker]
    SC -.-> Worker
    PC -.-> Worker

    Worker -.-> DB
```

Solid connections represent implemented components.
Dashed connections represent planned consumer functionality.

## RabbitMQ Topology

NotificationHub uses a durable direct exchange to route notification messages to dedicated queues.

**Exchange:** `notification.exchange`

**Exchange Type:** Direct

| Notification Type | Routing Key | Queue |
|---|---|---|
| Email | email | email.queue |
| SMS | sms | sms.queue |
| Push | push | push.queue |

### Messaging Features

- Durable exchange and queues
- Persistent messages
- JSON message serialization
- Full payload message contracts
- Shared topology initialization
- Centralized connection management
- Thread-safe connection initialization
- Automatic connection recovery
- Independent publishing channels
- Asynchronous message publishing

## Database Design

NotificationHub uses SQL Server with Entity Framework Core Code First.

### Notifications

Stores notification content, recipient information, notification type, and lifecycle status.

### NotificationAttempts

Stores individual notification processing attempts, retry counts, execution results, error messages, and processing timestamps.

```mermaid
erDiagram
    Notifications ||--o{ NotificationAttempts : contains

    Notifications {
        guid Id PK
        byte Type
        string Recipient
        string Subject
        string Content
        byte Status
        datetime CreatedAt
        string CreatedBy
    }

    NotificationAttempts {
        long Id PK
        guid NotificationId FK
        int RetryCount
        bool IsSuccessful
        string ErrorMessage
        datetime StartedAt
        datetime CompletedAt
        string CompletedBy
    }
```

## Notification Lifecycle

The target notification lifecycle consists of the following statuses:

| Status | Value | Description |
|---|---:|---|
| Pending | 0 | Notification created in the database |
| Queued | 1 | Publisher operation completed |
| Processing | 2 | Notification is being processed |
| Succeeded | 3 | Notification successfully processed |
| Retrying | 4 | Notification is waiting for another attempt |
| Failed | 5 | Notification processing failed |

Currently, the Pending and Queued transitions are implemented. Remaining transitions will be introduced during consumer and retry development.

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| POST | /api/notifications | Create and publish a notification |
| GET | /api/notifications | Retrieve all notifications |
| GET | /api/notifications/{id} | Retrieve notification details and processing attempts |

### Create Notification

**Request**

```json
{
    "type": 1,
    "recipient": "test@example.com",
    "subject": "NotificationHub Test",
    "content": "This is a test notification."
}
```

### Notification Types

| Type | Value |
|---|---:|
| Email | 1 |
| SMS | 2 |
| Push | 3 |

### HTTP Status Codes

| Status Code | Description |
|---|---|
| 200 OK | Notification data successfully retrieved |
| 202 Accepted | Notification accepted for asynchronous processing |
| 400 Bad Request | Invalid request or validation failure |
| 404 Not Found | Notification not found |
| 500 Internal Server Error | Unexpected application error |

## Getting Started

### Prerequisites

- .NET 10 SDK
- SQL Server
- RabbitMQ Server
- Erlang/OTP compatible with the installed RabbitMQ version
- Visual Studio or another .NET-compatible IDE

### Installation

Clone the repository:

```bash
git clone https://github.com/CanDemirbuken/NotificationHub.git
cd NotificationHub
```

Restore dependencies:

```bash
dotnet restore
```

Configure the SQL Server connection string and RabbitMQ settings in the application configuration files.

Apply database migrations:

```bash
dotnet ef database update --project NotificationHub.Infrastructure --startup-project NotificationHub.API
```

Run the API:

```bash
dotnet run --project NotificationHub.API
```

Open Swagger using the application URL displayed in the terminal.

RabbitMQ Management UI:

```text
http://localhost:15672
```

The RabbitMQ Management plugin must be enabled.

## Development Roadmap

### M01 - Architecture & Project Setup

- [x] Solution and project structure
- [x] Technology stack definition
- [x] Domain entities and enums
- [x] Database design
- [x] Entity Framework Core configuration
- [x] Initial database migration

### M02 - RabbitMQ Producer

- [x] RabbitMQ topology
- [x] Connection management
- [x] Publisher service
- [x] Request and response DTOs
- [x] Notification service
- [x] Notification controller
- [x] Integration verification

### M03 - RabbitMQ Consumer

- [ ] Consumer architecture
- [ ] Notification sender interface
- [ ] Email, SMS, and Push sender implementations
- [ ] Notification processing service
- [ ] RabbitMQ consumer implementation
- [ ] Manual acknowledgements
- [ ] Prefetch configuration
- [ ] Worker lifecycle management
- [ ] Integration verification

### M04 - Retry & Dead Letter Queue

- [ ] Delayed retry mechanism
- [ ] Retry limits
- [ ] Message TTL
- [ ] Dead Letter Exchange
- [ ] Dead Letter Queue
- [ ] Manual notification retry

### M05 - Message Reliability

- [ ] Publisher confirms
- [ ] Idempotent message processing
- [ ] Duplicate message handling
- [ ] Database and message broker consistency
- [ ] Transactional Outbox pattern evaluation
- [ ] Connection failure handling
- [ ] Graceful shutdown

### M06 - Monitoring & Testing

- [ ] Structured logging with Serilog
- [ ] Unit testing with xUnit
- [ ] Integration testing
- [ ] Failure scenario testing
- [ ] Performance evaluation

### M07 - Portfolio & Documentation

- [ ] Final architecture documentation
- [ ] API documentation
- [ ] Usage examples
- [ ] Code quality review
- [ ] Final project review

## Engineering Principles

- SOLID Principles
- Clean Code
- Separation of Concerns
- Dependency Inversion
- Thin Controllers
- Asynchronous Programming
- KISS
- YAGNI

## Project Status

**Under Active Development**

The producer-side implementation is complete and initial integration tests have been performed successfully.

The next development milestone is RabbitMQ Consumer implementation.

Publisher confirms, retry mechanisms, idempotency, and database-message broker consistency are not yet implemented. The current implementation does not guarantee reliable end-to-end message delivery.

## Author

**Yaşarcan Demirbüken**

Software Engineer | Backend Developer

GitHub: [CanDemirbuken](https://github.com/CanDemirbuken)
