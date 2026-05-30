#!/bin/bash
echo "Starting ObservabilityComparison services..."

# Start ElasticApmService in background
(cd ElasticApmService && dotnet run) &
PID1=$!

# Start OpenTelemetryService in background
(cd OpenTelemetryService && dotnet run) &
PID2=$!

echo "ElasticApmService PID: $PID1 (port 5001)"
echo "OpenTelemetryService PID: $PID2 (port 5002)"
echo "Press Ctrl+C to stop both services"

trap "kill $PID1 $PID2; exit" INT TERM
wait
