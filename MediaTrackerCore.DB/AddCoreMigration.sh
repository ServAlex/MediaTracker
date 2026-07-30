#!/bin/bash

cd ../MediaTrackerCore || exit
dotnet ef migrations add "${1:-no_name_given}" --project ../MediaTrackerCore.DB --startup-project ../MediaTrackerCore --verbose
cd ../MediaTrackerCore.DB || exit