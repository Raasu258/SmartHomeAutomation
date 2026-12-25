# SmartHome Automation

**The goal: a home that takes care of its own food.** That's more than a kitchen that cooks. It also means everything the kitchen needs
around it: storing food, using it up before it spoils, planning meals, ordering what's missing, cooking, and cleaning up afterwards.

- **Everything in one loop.** Plan a meal, and whatever is missing lands on the shopping list. Scan the receipt, and the pantry is up to
  date. Cook, and the ingredients are taken out of stock.
- **Local first.** It runs on your own hardware, and your data stays there. No account and no cloud needed. The app asks only one outside
  service: Open Food Facts, when you scan a barcode it doesn't know yet.
- **Free and open source.** Use it, read it, change it and share it, under the [AGPL-3.0](LICENSE).

| | What it's for | Status |
|---|---|---|
| **Storage** | Know what's there, how much, and where it is | works |
| **Less spoilage** | See what expires soon, use it first, and get recipes for it | works |
| **Recipes and week plan** | Decide what to cook and check whether everything is there | works |
| **Shopping list** | Fills itself from planned meals and minimum stock | works |
| **Ordering** | Order the missing food and ingredients from the list | planned |
| **Home Assistant** | Notifications, dashboards and voice, using the data from here | built, not yet tried with a real installation |
| **Automatic kitchen** | Fetches ingredients, cooks, washes up and puts everything away | works as a 3D simulation, no real hardware yet |

| Everyday app | Simulated kitchen |
|---|---|
| ![Overview with recipes for food that expires soon and the next planned meals](src/docu/images/home.png) | ![3D kitchen: the lift brings a pot from the cupboard under the counter up to the belt](src/docu/images/kitchen-lift.png) |

The app is useful without any machines. The kitchen is an extra on top, and it can grow one device at a time.

> This is a learning project and a work in progress.

## What it can do today

### Pantry

- **Stock** by storage location, with best-before dates. What expires first gets used first.
- **Add items** by hand, by barcode (with Open Food Facts) or by scanning a receipt
- **Product catalog** with pictures, categories, pack sizes, barcodes and a minimum stock
- **History** of everything added, used or thrown away

![Stock list with amounts, locations and best-before dates](src/docu/images/stock.png)

### Shopping list

- **Fills itself** from the meals planned for the next two weeks and from the minimum stock
- **Clears itself** once enough has been added to the pantry, for example by scanning the receipt
- **Your own entries** for everything else, such as batteries

### Recipes and planning

- **Recipes** with ingredients, steps, diet and allergens, plus a check whether everything is in stock
- **Suggestions** for food that expires soon
- **Week plan**, with ingredients reserved as soon as cooking starts
- **Machine recipes:** the same recipe as exact actions, with grams, degrees and seconds. The app drafts them, you check them.

| Recipe and machine recipe | Week plan |
|---|---|
| ![Recipe with ingredients, steps and machine recipe](src/docu/images/recipe.png) | ![Week plan with planned meals](src/docu/images/plan.png) |

### Home Assistant

The app knows about food, and Home Assistant knows about the house. Connecting them means neither has to be rebuilt inside the other.

- **Sensors** over MQTT for the shopping list, food that expires soon, low stock, the next planned meal, and what the kitchen is doing
- **Example automations** to copy: send the shopping list on Saturday, warn about low stock, call for help when the kitchen is waiting
- **The other way round:** Home Assistant can add things to the shopping list, for example by voice

The sensors are covered by automated tests, but none of this has run against a real Home Assistant yet.

### Simulated 3D kitchen

A virtual version of the kitchen line. It behaves the way the real one is meant to, so ideas can be tried out before anything gets built.

- **Build your own kitchen** in the browser, or start with the default one
- **Everything has to travel:** compartments on rails, a lift, a conveyor belt, and a cupboard for pots
- **Every box and pot is tracked:** where it is, what was in it, and whether it may be reused or has to be washed first
- **Dishwasher in the loop:** its rack comes up to the belt, washes, dries, and everything goes back to a free compartment
- **Simulated physics:** heating takes time, frozen food cools the pot, and weak motors stall under heavy loads
- **Virtual ESP32 controllers** with real pin limits and live signals
- **Faults on purpose:** cut the water, cause a leak or crash a controller, and see how the kitchen reacts
- **Test runs** that leave your real stock untouched
- **People fill the gaps:** if no station can do a step, the kitchen stops and asks you

![Dishwasher: the rack is down and washing the used boxes and the pot](src/docu/images/kitchen-dishwasher.png)

![Build mode with a selected ESP32 controller and everything that can be added](src/docu/images/kitchen-build.png)

### Around it

- German and English
- Runs at home in containers, with an optional household password, HTTPS and daily backups

## What's planned

**Ordering**

- [ ] Order missing food and ingredients straight from the shopping list, once you've confirmed it

**Home Assistant**

- [ ] Run it with a real installation, with notifications on the phone and a kitchen dashboard
- [ ] Start and follow cooking from Home Assistant

**Pantry and app**

- [ ] Use the history to show consumption per week and suggest a minimum stock
- [ ] Remember prices from receipts
- [ ] Installable web app for the phone

**Next in the simulation**

- [ ] Second hob and several pots at once, for example pasta and sauce
- [ ] Warning when the order makes no sense, such as pasta before water
- [ ] Gripper on a rail that tips boxes into the pot without splashing, and stirs
- [ ] Draining pasta
- [ ] A spot where a person cuts or prepares ingredients before they go into the pot
- [ ] One spice carousel instead of a separate station for salt, pepper and oil

**Real hardware**

- [ ] ESP32 firmware that speaks the same messages as the simulator
- [ ] First real station: a dispenser with a scale
- [ ] Replace the virtual devices with real ones, one at a time

## The end goal

A home that takes care of the whole round, with a real kitchen line doing the work:

```
plan → order → store → fetch → cook → serve → wash → store again
```

You choose what you'd like to eat. The app checks the stock, starts with what expires first, and orders what's missing. Home
Assistant tells you when something needs you, or when dinner is ready. The kitchen brings the ingredients out of the cupboards, cooks, and puts clean
boxes and pots back in their place. Whatever it can't do, it asks a person to do, so it's useful from the first real station on.

## Try it

You need Podman or Docker with Compose.

```bash
cp .env.example .env
```

For the 3D kitchen, set these two lines in `.env`:

```
COMPOSE_PROFILES=broker,simulation
MQTT_HOST=mqtt
```

Then start it and load the example data:

```bash
podman compose up -d --build
curl -X POST http://localhost:8081/api/dev/seed
```

Open <http://localhost:8081>. For the kitchen, go to **Jobs → Kitchen → Build → Set up the default kitchen**.

It's made for a home network, not for the open internet. Set `AUTH_PASSWORD` in `.env` if others share your network.

## How it's built

.NET 11 · ASP.NET Core · EF Core · PostgreSQL · Blazor WebAssembly · Three.js · MQTT · nginx

One server with two modules: **Inventory** knows what's there, **Kitchen** knows what gets cooked. The simulator is a separate program
and talks to the server over MQTT, just as real devices will later.

The documentation is in German:

- [Overview and setup](src/docu/README.md)
- [Architecture](src/docu/architecture.md)
- [Simulated kitchen and building a real station](src/docu/simulated-kitchen.md)
- [Machine recipes](src/docu/machine-recipes.md)
- [Home Assistant](src/docu/home-assistant.md)
- [Vision](src/vision/README.md)

## License

Copyright (C) 2026 Raasu. Licensed under the [GNU Affero General Public License, version 3](LICENSE) (AGPL-3.0-only).

In short: you may use, change and share it, also commercially. If you share a changed version, or let others use one over a network, you have
to give them its source code under the same license. It comes without any warranty. The [license text](LICENSE) is what counts.

Included parts from others keep their own licenses, for example Three.js ([MIT](src/SmartHomeAutomation.Web/wwwroot/twin/lib/LICENSE-three.txt)).
