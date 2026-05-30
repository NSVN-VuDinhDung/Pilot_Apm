# ObservabilityComparison

So sánh **Elastic APM Agent** vs **OpenTelemetry SDK** trong .NET 10,  
cả hai đều gửi traces lên APM Server và log JSON vào Elasticsearch.

---

## Kiến trúc

```
┌─────────────────────┐        HTTP         ┌──────────────────────┐
│  ElasticApmService  │ ◄──────────────────► │ OpenTelemetryService │
│     port 5001       │                      │      port 5002       │
│                     │                      │                      │
│  Elastic.Apm Agent  │                      │  OpenTelemetry SDK   │
│  Serilog → ES       │                      │  Serilog → ES        │
└──────┬──────────────┘                      └──────┬───────────────┘
       │ Traces                                     │ OTLP/gRPC Traces
       ▼                                            ▼
┌──────────────────────────────────────────────────────────────────┐
│                    APM Server :8200                              │
└──────────────────────────────────────────────────────────────────┘
       │                                            │
       ▼                                            ▼
┌──────────────────────────────────────────────────────────────────┐
│               Elasticsearch :9200 / Kibana :5601                 │
└──────────────────────────────────────────────────────────────────┘
```

---

## Yêu cầu

- .NET 10 SDK
- Docker containers đang chạy:
  - Elasticsearch: `http://localhost:9200`
  - Kibana: `http://localhost:5601`
  - APM Server: `http://localhost:8200`

---

## Chạy

```bash
# Terminal 1
cd ElasticApmService
dotnet run

# Terminal 2
cd OpenTelemetryService
dotnet run
```

Hoặc dùng script:
```bash
chmod +x run-all.sh
./run-all.sh
```

---

## API Endpoints

### ElasticApmService (port 5001)

| Method | Route | Mô tả |
|--------|-------|-------|
| GET | `/api/products` | Lấy tất cả sản phẩm |
| GET | `/api/products/{id}` | Lấy sản phẩm theo id |
| POST | `/api/products` | Tạo sản phẩm mới |
| PUT | `/api/products/{id}` | Cập nhật sản phẩm |
| DELETE | `/api/products/{id}` | Xóa sản phẩm |
| GET | `/api/products/distributed-trace` | Gọi sang OpenTelemetryService |
| GET | `/health` | Health check (excluded khỏi APM) |

### OpenTelemetryService (port 5002)

| Method | Route | Mô tả |
|--------|-------|-------|
| GET | `/api/orders` | Lấy tất cả đơn hàng |
| GET | `/api/orders/{id}` | Lấy đơn hàng theo id |
| POST | `/api/orders` | Tạo đơn hàng mới |
| PUT | `/api/orders/{id}/status` | Cập nhật trạng thái |
| DELETE | `/api/orders/{id}` | Xóa đơn hàng |
| GET | `/api/orders/distributed-trace` | Gọi sang ElasticApmService |
| GET | `/health` | Health check (excluded khỏi OTel) |

---

## Test nhanh

```bash
# Test ElasticApmService
curl http://localhost:5001/api/products
curl http://localhost:5001/api/products/distributed-trace

# Test OpenTelemetryService
curl http://localhost:5002/api/orders
curl http://localhost:5002/api/orders/distributed-trace

# Health check (không xuất hiện trong APM/trace)
curl http://localhost:5001/health
curl http://localhost:5002/health
```

---

## Xem kết quả trong Kibana

1. **APM → Services**: thấy `elastic-apm-service` và `otel-service`
2. **APM → Traces**: thấy distributed trace khi gọi `/distributed-trace`
3. **Discover → Logs**: index `elastic-apm-service-logs-*` và `otel-service-logs-*`

### Correlate Log ↔ Trace

Trong Kibana Discover, mỗi log document có field:
- **ElasticApmService**: `ElasticApmTraceId`, `ElasticApmTransactionId`, `ElasticApmSpanId`
- **OpenTelemetryService**: `TraceId`, `SpanId` (từ Serilog.Enrichers.Span)

---

## So sánh cấu hình

| | ElasticApmService | OpenTelemetryService |
|---|---|---|
| **Package** | `Elastic.Apm.AspNetCore` | `OpenTelemetry.Extensions.Hosting` + Instrumentation |
| **Setup** | `app.UseElasticApm(config)` | `builder.Services.AddOpenTelemetry().WithTracing(...)` |
| **Route exclusion** | `TransactionIgnoreUrls` trong appsettings | `opts.Filter` lambda trong code |
| **Log correlation** | `Enrich.WithElasticApmCorrelationInfo()` | `Enrich.WithSpan()` |
| **Export target** | APM Server trực tiếp (HTTP/JSON) | APM Server qua OTLP/gRPC |
| **Config location** | Toàn bộ trong `appsettings.json` | Mix: code + appsettings |

