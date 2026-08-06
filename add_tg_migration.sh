#!/bin/bash

cd MediaTrackerTelegramBot
dotnet ef migrations add "${1:-no_name_given}" --project ../MediaTrackerTelegramBot.DB --startup-project ../MediaTrackerTelegramBot --verbose
cd ..