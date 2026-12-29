# NotificationHub

NotificationHub is a message-driven notification system built with .NET 10, RabbitMQ, SQL Server, and Entity Framework Core.

The project demonstrates asynchronous notification processing, message-oriented architecture, concurrent message consumption, and messaging reliability patterns using the native RabbitMQ .NET client.

NotificationHub supports three notification types:

- Email
- SMS
- Push Notification

The project is designed as a hands-on learning and portfolio project focused on RabbitMQ and backend software architecture. Notification delivery is simulated without integrating external providers.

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
- Microsoft.Extensions.Logging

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
| NotificationHub.Core | Domain entities, enums, interfaces, DTOs, exceptions, and message contracts |
| NotificationHub.Infrastructure | Database persistence, RabbitMQ infrastructure, notification senders, and service implementations |
| NotificationHub.Worker | Consumer orchestration, background message consumption, and worker lifecycle management |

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

    EQ --> EC[Email Consumer]
    SQ --> SC[SMS Consumer]
    PQ --> PC[Push Consumer]

    Worker[NotificationHub.Worker] -.->|Manages| EC
    Worker -.->|Manages| SC
    Worker -.->|Manages| PC

    EC --> Processing[Notification Processing Service]
    SC --> Processing
    PC --> Processing

    Processing --> DB

    Processing --> ES[Email Sender]
    Processing --> SS[SMS Sender]
    Processing --> PS[Push Sender]
```

The API accepts notification requests, persists notification records, and publishes messages to RabbitMQ.

The Worker consumes messages asynchronously, executes the appropriate notification sender, records processing attempts, and acknowledges processed messages.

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
- JSON message serialization and deserialization
- Full payload message contracts
- Shared topology initialization
- Centralized connection management
- Thread-safe connection initialization
- Automatic connection recovery
- Independent publishing channels
- Asynchronous message publishing
- Asynchronous event-driven message consumption
- Independent consumer channels
- Manual message acknowledgements
- Negative acknowledgements and message requeueing
- Prefetch configuration
- Concurrent notification processing
- Message validation and exception classification
- Cooperative cancellation and graceful shutdown

## Consumer Architecture

NotificationHub uses a single Worker Service to manage three independent RabbitMQ consumer instances.

Each consumer has a dedicated channel while sharing a single RabbitMQ connection within the Worker process.

```mermaid
flowchart TD
    Worker[NotificationWorker]
    CM[RabbitMQ Connection Manager]
    Connection[Shared RabbitMQ Connection]

    Worker --> CM
    CM --> Connection

    Connection --> C1[Email Channel]
    Connection --> C2[SMS Channel]
    Connection --> C3[Push Channel]

    C1 --> EC[Email Consumer]
    C2 --> SC[SMS Consumer]
    C3 --> PC[Push Consumer]

    EC --> EQ[email.queue]
    SC --> SQ[sms.queue]
    PC --> PQ[push.queue]
```

| Configuration | Value |
|---|---|
| Worker Services | 1 |
| RabbitMQ Connections per Worker | 1 |
| Consumer Instances | 3 |
| Consumer Channels | 3 |
| Prefetch Count per Consumer | 1 |
| Automatic Acknowledgement | Disabled |
| Graceful Shutdown Budget | 30 seconds |
| Host Shutdown Timeout | 45 seconds |

Each consumer processes messages sequentially within its own channel, while Email, SMS, and Push consumers operate independently and concurrently.

### Consumer Responsibilities

- Channel creation and lifecycle management
- Queue subscription
- Message deserialization and validation
- Per-message dependency injection scope creation
- Notification processing service resolution
- Manual ACK/NACK management
- Exception and cancellation handling
- Resource cleanup

## Message Processing

The notification processing service manages the notification lifecycle and delegates delivery to the appropriate sender implementation.

```mermaid
flowchart TD
    A[Receive Message] --> B[Deserialize Message]
    B --> C[Validate Message]
    C --> D[Create DI Scope]
    D --> E[Load Notification]
    E --> F{Already Processed?}

    F -->|Yes| ACK[ACK Message]
    F -->|No| G[Create or Reuse Attempt]

    G --> H[Set Status to Processing]
    H --> I[Persist Processing State]
    I --> J[Execute Notification Sender]

    J -->|Success| K[Set Status to Succeeded]
    J -->|Failure| L[Set Status to Failed]

    K --> M[Persist Attempt Result]
    L --> M

    M --> ACK
```

### Notification Senders

All notification senders implement a common `INotificationSender` interface.

| Sender | Delivery Type | Simulated Duration |
|---|---|---:|
| EmailSender | Email | 1000 ms |
| SmsSender | SMS | 500 ms |
| PushSender | Push | 250 ms |

Sender implementations are independent of RabbitMQ and database persistence.

### Message Acknowledgement Strategy

| Scenario | Consumer Behaviour |
|---|---|
| Successful notification processing | ACK |
| Delivery failure successfully persisted | ACK |
| Previously processed message | ACK |
| Invalid JSON | NACK without requeue |
| Invalid notification message | NACK without requeue |
| Unexpected processing error | NACK with requeue |
| Cancelled message processing | Leave unacknowledged |

Messages are acknowledged only after the processing service completes successfully.

A notification delivery failure is considered a processed message when its failure result has been successfully persisted.

Controlled retry and dead-letter handling will be introduced in the next development milestone.

### Basic Idempotency and Redelivery

NotificationHub currently implements basic duplicate processing protection:

- Successfully completed notifications are not processed again.
- Previously completed attempts are not executed again.
- Incomplete attempts are reused when messages are redelivered.
- RabbitMQ redelivery does not increase the application-level retry count.
- A unique database index prevents duplicate attempt records for the same notification and retry count.

These mechanisms provide basic duplicate processing protection but do not guarantee exactly-once notification delivery.

### Graceful Shutdown

The Worker implements cooperative graceful shutdown to reduce interruption of active message processing.

- Stop accepting new messages.
- Allow active message processing to complete.
- Apply a shared 30-second graceful shutdown budget.
- Request cancellation when the shutdown deadline is reached.
- Dispose consumer channels and release resources.
- Allow unacknowledged messages to become eligible for redelivery when their channels close.

The shutdown budget is cooperative and does not guarantee that unresponsive operations will terminate within 30 seconds.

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

### Database Constraints and Indexes

- Primary key on Notifications.Id
- Primary key on NotificationAttempts.Id
- Foreign key relationship between Notifications and NotificationAttempts
- Composite index on notification status and creation date
- Unique composite index on NotificationId and RetryCount
- Nullable attempt result and completion fields for incomplete processing attempts
- UTC timestamps for notification and attempt tracking

## Notification Lifecycle

| Status | Value | Description | Implementation |
|---|---:|---|---|
| Pending | 0 | Notification created in the database | Implemented |
| Queued | 1 | Publisher operation completed | Implemented |
| Processing | 2 | Notification is being processed | Implemented |
| Succeeded | 3 | Notification successfully processed | Implemented |
| Retrying | 4 | Notification is waiting for another attempt | Planned |
| Failed | 5 | Notification processing failed | Implemented |

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Queued
    Pending --> Processing
    Queued --> Processing
    Processing --> Succeeded
    Processing --> Failed
    Succeeded --> [*]
    Failed --> [*]
```

The current lifecycle supports notification creation, asynchronous publishing, processing, successful completion, and failure tracking.

Retrying transitions will be introduced during M04.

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
- Entity Framework Core CLI tools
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

Configure the SQL Server connection string and RabbitMQ settings in the API and Worker application configuration files.

Apply database migrations:

```bash
dotnet ef database update --project NotificationHub.Infrastructure --startup-project NotificationHub.API
```

### Running the Application

Start the API:

```bash
dotnet run --project NotificationHub.API
```

Start the Worker in a separate terminal:

```bash
dotnet run --project NotificationHub.Worker
```

Open Swagger using the application URL displayed in the API terminal.

RabbitMQ Management UI:

```text
http://localhost:15672
```

The RabbitMQ Management plugin must be enabled.

The API and Worker initialize the shared RabbitMQ topology independently, allowing either application to start first.

### Testing the Application

1. Start SQL Server and RabbitMQ.
2. Start the API and Worker applications.
3. Create a notification using Swagger.
4. Observe the Worker processing logs.
5. Retrieve notification details using the GET endpoint.
6. Verify notification status and attempt records.
7. Monitor queues and consumers using RabbitMQ Management.

## Integration Verification

Manual integration verification has been performed for the following scenarios:

| Scenario | Result |
|---|---|
| Notification creation and publishing | Passed |
| Email notification processing | Passed |
| SMS notification processing | Passed |
| Push notification processing | Passed |
| Concurrent notification processing | Passed |
| Notification status persistence | Passed |
| Notification attempt tracking | Passed |
| Live API-to-Worker processing | Passed |
| Incomplete attempt reuse | Passed |
| Message redelivery | Passed |
| Idle worker shutdown | Passed |
| Active processing completion during shutdown | Database result verified |

Automated integration tests and comprehensive failure scenario testing are planned for later milestones.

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

- [x] Consumer architecture
- [x] Notification sender interface
- [x] Email, SMS, and Push sender implementations
- [x] Notification processing service
- [x] RabbitMQ consumer implementation
- [x] Message deserialization and validation
- [x] Custom exception handling
- [x] Per-message dependency injection scopes
- [x] Manual acknowledgements
- [x] Prefetch configuration
- [x] Basic idempotency protection
- [x] Incomplete attempt reuse
- [x] Cancellation handling
- [x] Consumer channel lifecycle management
- [x] Worker lifecycle management
- [x] Basic graceful shutdown
- [x] Functional integration verification

### M04 - Retry & Dead Letter Queue

- [ ] Delayed retry mechanism
- [ ] Retry limits
- [ ] Message TTL
- [ ] Dead Letter Exchange
- [ ] Dead Letter Queue
- [ ] Manual notification retry

### M05 - Message Reliability

- [ ] Publisher confirms
- [ ] Advanced idempotent message processing
- [ ] Concurrent duplicate message handling
- [ ] Database and message broker consistency
- [ ] Transactional Outbox pattern evaluation
- [ ] Connection failure handling
- [ ] ACK/NACK failure recovery
- [ ] Graceful shutdown hardening

### M06 - Monitoring & Testing

- [ ] Structured logging with Serilog
- [ ] Unit testing with xUnit
- [ ] Automated integration testing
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
- Explicit Resource Ownership
- KISS
- YAGNI

## Project Status

**Under Active Development**

**Completed Milestones:** 3 / 7

The producer and consumer implementations are complete within the current functional scope.

NotificationHub supports asynchronous notification publishing, concurrent message consumption, simulated notification delivery, notification lifecycle management, processing attempt tracking, manual acknowledgements, basic idempotency protection, and cooperative graceful shutdown.

The next development milestone is **M04 - Retry & Dead Letter Queue**.

### Current Limitations

- Notification delivery is simulated.
- Publisher confirms are not yet implemented.
- Controlled retry and dead-letter queues are not yet implemented.
- Invalid messages rejected without requeue are discarded.
- Unexpected processing failures may cause repeated immediate redelivery.
- Database and message broker consistency is not guaranteed.
- Basic idempotency does not guarantee exactly-once delivery.
- ACK/NACK failure recovery requires further development.
- Graceful shutdown requires additional failure and timeout testing.
- Automated test coverage is not yet implemented.

The current implementation demonstrates functional asynchronous notification processing but does not guarantee reliable end-to-end message delivery under all failure conditions.

## Author

**Yaşarcan Demirbüken**

Software Engineer | Backend Developer

GitHub: [CanDemirbuken](https://github.com/CanDemirbuken)
