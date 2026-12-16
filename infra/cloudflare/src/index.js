import html from "../mantenimiento.html";
import { atender } from "./mantenimiento.js";

export default {
  fetch: (peticion) => atender(peticion, (p) => fetch(p), html)
};
