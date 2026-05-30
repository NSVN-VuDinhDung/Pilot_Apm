#!/bin/bash
echo "=== Testing ElasticApmService (port 5001) ==="
echo ""
echo "--- GET /api/products ---"
curl -s http://localhost:5001/api/products | head -c 200
echo ""
echo ""
echo "--- GET /health (should be excluded from APM) ---"
curl -s http://localhost:5001/health
echo ""
echo ""
echo "--- GET /api/products/distributed-trace ---"
curl -s http://localhost:5001/api/products/distributed-trace | head -c 300
echo ""
echo ""
echo "=== Testing OpenTelemetryService (port 5002) ==="
echo ""
echo "--- GET /api/orders ---"
curl -s http://localhost:5002/api/orders | head -c 200
echo ""
echo ""
echo "--- GET /health (should be excluded from OTel) ---"
curl -s http://localhost:5002/health
echo ""
echo ""
echo "--- GET /api/orders/distributed-trace ---"
curl -s http://localhost:5002/api/orders/distributed-trace | head -c 300
echo ""
