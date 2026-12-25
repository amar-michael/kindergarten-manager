import { Component, inject } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { KindergartenStore } from '../../core/kindergarten-store';
import { kindergartenStyle, monogram } from '../../shared/kindergarten-color';

@Component({
  selector: 'app-kindergarten-list',
  imports: [RouterLink, NgTemplateOutlet],
  templateUrl: './kindergarten-list.html',
})
export class KindergartenList {
  private readonly store = inject(KindergartenStore);

  protected readonly failed = this.store.failed;
  /** undefined while loading. */
  protected readonly kindergartens = this.store.list;
  protected readonly current = this.store.current;
  protected readonly planning = this.store.planning;
  protected readonly inactive = this.store.inactive;
  protected readonly currentYear = this.store.currentYear;
  protected readonly nextYear = this.store.nextYear;
  protected readonly style = kindergartenStyle;
  protected readonly monogram = monogram;

  constructor() {
    this.store.reload();   // fresh numbers of children each time the page opens
  }
}
