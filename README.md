# SmartHome Automation

**The goal: a kitchen that cooks by itself.** It knows what's in stock, plans the meals, writes the shopping list, and one day fetches
the ingredients, cooks and cleans up on its own.

Pantry, recipes and planning already work. The machines are still virtual: a simulated kitchen behaves like the real
one is meant to, so every idea can be tried out before anything gets built.

![3D kitchen: the lift brings a pot from the cupboard under the counter up to the belt](src/docu/images/kitchen-lift.png)

> This is a learning project and a work in progress. No real kitchen hardware is connected yet.

## What it can do today

### Pantry

- **Stock** by storage location, with best-before dates. What expires first gets used first.
- **Add items** by hand, by barcode (with Open Food Facts) or by scanning a receipt
- **Shopping list** that fills itself from planned meals and minimum stock
- **History** of everything added, used or thrown away

| Overview | Stock |
|---|---|
| ![Overview with recipes for food that expires soon](src/docu/images/home.png) | ![Stock list with amounts, locations and best-before dates](src/docu/images/stock.png) |

### Recipes and planning

- **Recipes** with ingredients, steps, diet and allergens, plus a check whether everything is in stock
- **Suggestions** for food that expires soon
- **Week plan**, with ingredients reserved as soon as cooking starts
- **Machine recipes:** the same recipe as exact actions, with grams, degrees and seconds. The app drafts them, you check them.

| Recipe and machine recipe | Week plan |
|---|---|
| ![Recipe with ingredients, steps and machine recipe](src/docu/images/recipe.png) | ![Week plan with planned meals](src/docu/images/plan.png) |

### Simulated 3D kitchen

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
- Home Assistant connection over MQTT (built, but not yet tested with a real installation)

## What's planned

**Next in the simulation**

- [ ] Second hob and several pots at once, for example pasta and sauce
- [ ] Warning when the order makes no sense, such as pasta before water
- [ ] Gripper on a rail that tips boxes into the pot without splashing, and stirs
- [ ] Draining pasta
- [ ] One spice carousel instead of a separate station for salt, pepper and oil

**Real hardware**

- [ ] ESP32 firmware that speaks the same messages as the simulator
- [ ] First real station: a dispenser with a scale
- [ ] Replace the virtual devices with real ones, one at a time

## The end goal

A real kitchen line that does the whole round by itself:

```
plan → shop → store → fetch → cook → serve → wash → store again
```

You choose what you'd like to eat. The kitchen checks the stock, brings the ingredients out of the cupboards, cooks, and puts clean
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
- [Vision](src/vision/README.md)
