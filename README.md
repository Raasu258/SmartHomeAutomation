# SmartHome Automation

**The goal: a home that does its own chores.** If something has to be done by hand again and again, it should run by itself one day.

**The kitchen comes first.** It's the biggest chore of all, and it needs a lot around it: storing food, using it up before it spoils,
planning meals, ordering what's missing, cooking and cleaning up. That's where the work goes right now.

**You can use it today without any machines**, as a storage and household manager in the spirit of [Grocy](https://grocy.info): stock,
best-before dates, recipes, week plan and shopping list. It's built from the start to grow into the automation parts.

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
| **Automatic kitchen** | Fetches ingredients, cooks, washes up and puts everything away | works as a 3D simulation, no real hardware yet |
| **Home Assistant** | The link to the rest of the house: notifications, dashboards, voice | built, not yet tried with a real installation |

| Everyday app | Simulated kitchen |
|---|---|
| ![Overview with recipes for food that expires soon and the next planned meals](src/docu/images/home.png) | ![3D kitchen: the first pot is on the hob while the second one rolls out of the lift onto the belt](src/docu/images/kitchen-lift.png) |

> This is a learning project and a work in progress.

## Why I'm building this

My mindset, in this project and in general, is full automation of everything manual. Every chore a machine takes over is time and effort
you get back.

I also want to learn robotics along the way. Maybe one day I'll build a robot that does all of this, but that's a very, very long-term goal.
Until then, I'm starting with what is far easier and possible with today's technology: **stations that each do one job well**, and later a
**robotic hand** for what stations can't do. That way each step already takes some of the manual work away, instead of everything waiting for
the perfect robot.

## What it can do today

### Pantry

- **Stock** by storage location, with best-before dates. What expires first gets used first.
- **Add items** by hand, by barcode (with Open Food Facts) or by scanning a receipt
- **Product catalog** with pictures, categories, pack sizes, barcodes and a minimum stock
- **Product names in each language:** one person sees "Milk", another "Milch", and the search finds both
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

The app knows about food, and Home Assistant knows about the house. Connecting them
means neither has to be rebuilt inside the other. The connection stays inside your own network.

- **Sensors** over MQTT for the shopping list, food that expires soon, low stock, the next planned meal, and what the kitchen is doing
- **Example automations** to copy: send the shopping list on Saturday, warn about low stock, call for help when the kitchen is waiting
- **The other way round:** Home Assistant can add things to the shopping list, for example by voice

The sensors are covered by automated tests, but none of this has run against a real Home Assistant yet.

### Simulated 3D kitchen

A virtual version of the kitchen line. It behaves the way the real one is meant to, so ideas can be tried out before anything gets built.

- **Build your own kitchen** in the browser, or start with the default one
- **Nothing moves by itself:** a slider with a push chain and a magnet moves pots onto the hob, driven rollers load the lift, and an arm turns dishes upside down for the rack
- **Everything has to travel:** a shuttle that pulls boxes out of the shelves, a lift, a conveyor belt, and a cupboard for pots
- **Two pots at once:** one simmers while the belt brings ingredients to the other
- **Thinks ahead:** the next ingredient is fetched while the pot is still heating, timed to arrive just when it's needed
- **Gentle pouring:** a gripper on a rail lowers each box into the pot before tipping it, so nothing splashes. Frozen food is poured straight from its own container.
- **Seasoning at the hob:** a small spoon is filled and weighed under the spice jars, then tipped over the pot. A spout brings water and oil.
- **Draining without tipping:** an arm lowers a strainer into the pot and a pump takes the water out, then rinses itself
- **Every box and pot is tracked:** where it is, what was in it, and whether it may be reused or has to be washed first
- **Dishwasher in the loop:** its rack comes up to the belt, washes, dries, and everything goes back to a free compartment
- **Simulated physics:** heating takes time, frozen food cools the pot, and weak motors stall under heavy loads
- **Virtual ESP32 controllers** with real pin limits and live signals
- **Test single parts** from the browser, like swinging an arm or opening a hatch, and see the exact MQTT messages a real device would get
- **Faults on purpose:** cut the water, cause a leak or crash a controller, and see how the kitchen reacts
- **Demo mode** to watch it cook without planning anything, and test runs for planned meals that leave your real stock untouched
- **People fill the gaps:** if no station can do a step, the kitchen stops and asks you

![One pot heats up while the gripper pours milk into the other](src/docu/images/kitchen-two-pots.png)

![The strainer hangs in the pot while the pump takes the water out](src/docu/images/kitchen-draining.png)

![Dishwasher: the rack is down and washing a pot and the used boxes](src/docu/images/kitchen-dishwasher.png)

![Build mode with a selected ESP32 controller and everything that can be added](src/docu/images/kitchen-build.png)

### Around it

- German and English, set separately on each device. Products and recipes can have their own texts in each language.
- Runs at home in containers, with an optional household password, HTTPS and daily backups

## What's planned

The kitchen comes first, the rest of the house follows.

**Roadmap**

1. Automate simple recipes first, using the current step and station logic.
2. Later, add a robot arm for more complex handling, such as cutting.
3. Add a camera to check the real state of food, pots and stations
   instead of relying only on what a station reports.

**Shopping, pantry and recipes**

- [ ] Scan a shopping list from a photo or PDF, just like a receipt today: match each line to a product, choose what was bought, and put it into storage
- [ ] Order missing food and ingredients straight from the shopping list, once you've confirmed it
- [ ] Use the history to show consumption per week and suggest a minimum stock
- [ ] Remember prices from receipts
- [ ] Installable web app for the phone

**Next in the simulation**

- [ ] Two pots for one recipe, for example pasta and sauce, ready at the same time
- [ ] Warning when the order makes no sense, such as pasta before water
- [ ] Let the gripper stir as well, so the pot never has to leave the hob
- [ ] A spot where a person cuts or prepares ingredients before they go into the pot

**Real hardware**

- [ ] ESP32 firmware that speaks the same messages as the simulator
- [ ] First real station: a dispenser with a scale
- [ ] Replace the virtual devices with real ones, one at a time

**The rest of the house**

Home Assistant can already do most of this, so it isn't rebuilt here. The idea is to link the things that need information from each
other, locally: this app shares what it knows about food, plans and the kitchen, and Home Assistant acts on it or reports back.

- [ ] Run with a real Home Assistant installation, with notifications on the phone and a kitchen dashboard
- [ ] Start and follow cooking from Home Assistant

## The end goal

A home that takes care of its chores and only asks when it needs you. In the kitchen, that's the whole round:

```
plan → order → store → fetch → cook → serve → wash → store again
```

You choose what you'd like to eat. The app checks the stock, starts with what expires first, and orders what's missing. The kitchen brings
the ingredients out of the cupboards, cooks, and puts clean boxes and pots back in their place. Whatever it can't do, it asks a person to
do, so every part is useful on its own. And maybe, very far in the future, a robot takes over what's left.

## Running it yourself, updates and cloud

Running it on your own hardware is free. Two paid options are planned for later, once the project works well enough. **Neither exists yet:**

- **Update subscription:** for people who'd rather get priority updates and patches delivered than look after them themselves or want to support the project
- **Cloud version, by subscription:** hosted on my servers in Germany, for people who don't want to run a server

Both are optional. The source code is open under the AGPL-3.0 either way.

## Contributing

Everyone is welcome, whether you write code or just have an idea.

- **You miss a feature or found a bug?** Tell me in the [discussions](https://github.com/Raasu258/SmartHomeAutomation/discussions) or open
  an [issue](https://github.com/Raasu258/SmartHomeAutomation/issues). You don't need to write any code.
- **You want to build a feature?** Please ask in the discussions first. That way nobody spends time on something that doesn't fit or is
  already being worked on. After that, open a pull request.
- **Small fixes**, such as typos or an obvious bug, can go straight into a pull request.

Contributions are published under the same license as the project, the AGPL-3.0.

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
- [What the kitchen can cook](src/docu/dishes.md)
- [Machine recipes](src/docu/machine-recipes.md)
- [Home Assistant](src/docu/home-assistant.md)
- [Vision](src/vision/README.md)

## License

Copyright (C) 2026 Raasu. Licensed under the [GNU Affero General Public License, version 3](LICENSE) (AGPL-3.0-only).

In short: you may use, change and share it, also commercially. If you share a changed version, or let others use one over a network, you have
to give them its source code under the same license. It comes without any warranty. The [license text](LICENSE) is what counts.

Included parts from others keep their own licenses, for example Three.js ([MIT](src/SmartHomeAutomation.Web/wwwroot/twin/lib/LICENSE-three.txt)).
